using System.Text.Json;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LanguageInstitute.Infrastructure.Persistence;

/// <summary>Outbox rows and content are saved atomically, including explicit transactions.</summary>
public sealed class IndexNowSaveChangesInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Capture(DbContext? context)
    {
        if (context is null) return;
        context.ChangeTracker.DetectChanges();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        // Snapshot before SaveChanges accepts states or detaches hard-deleted rows.
        foreach (var entry in context.ChangeTracker.Entries().ToArray())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            var original = entry.State == EntityState.Added ? null : entry.Properties
                .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue, StringComparer.Ordinal);
            Collect(context, entry, original, paths);
        }
        // Public home/teacher cards and the weekly schedule embed the same catalog data.
        if (paths.Contains(IndexNowPaths.Courses) || paths.Contains(IndexNowPaths.Schedule))
        {
            paths.Add(IndexNowPaths.Home);
            paths.Add(IndexNowPaths.Teachers);
        }
        if (paths.Contains(IndexNowPaths.Faq) || paths.Contains(IndexNowPaths.Teachers))
            paths.Add(IndexNowPaths.Home);
        if (paths.Contains(IndexNowPaths.Teachers)) paths.Add(IndexNowPaths.Schedule);
        if (paths.Count == 0) return;
        // A failed SaveChanges leaves this row Added. Merge into it on retry.
        var pending = context.ChangeTracker.Entries<IndexNowOutboxMessage>()
            .FirstOrDefault(e => e.State == EntityState.Added)?.Entity;
        if (pending is null)
        {
            pending = new IndexNowOutboxMessage();
            context.Add(pending);
        }
        paths.UnionWith(JsonSerializer.Deserialize<string[]>(pending.PathsJson) ?? []);
        pending.PathsJson = JsonSerializer.Serialize(paths.Order(StringComparer.Ordinal));
    }

    private static void Collect(DbContext context, EntityEntry entry, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        switch (entry.Entity)
        {
            case SeoSetting setting:
                paths.Add(setting.RoutePath);
                if (original?.GetValueOrDefault("RoutePath") is string previousPath) paths.Add(previousPath);
                break;
            case User user:
                CollectTeacherByUserId(context, user.Id, paths);
                break;
            case Review review:
                if (review.Status == ReviewStatus.Approved || original?.GetValueOrDefault("Status") is ReviewStatus.Approved)
                {
                    paths.Add(IndexNowPaths.Home);
                    paths.Add(IndexNowPaths.About);
                    paths.Add(IndexNowPaths.Teachers);
                    paths.Add(IndexNowPaths.Courses);
                    if (review.TeacherUserId is int teacherId)
                        CollectTeacherByUserId(context, teacherId, paths);
                }
                break;
            case Tag tag when entry.State is not EntityState.Added:
                foreach (var articleSlug in context.Set<ArticleTag>().Where(link => link.TagId == tag.Id &&
                    link.Article.IsPublished && !link.Article.IsDeleted).Select(link => link.Article.Slug).ToArray())
                    paths.Add(IndexNowPaths.Article(articleSlug));
                break;
            case ArticleTag link:
                var taggedArticle = link.Article ?? context.Set<Article>().Find(link.ArticleId);
                if (taggedArticle is { IsPublished: true, IsDeleted: false })
                    paths.Add(IndexNowPaths.Article(taggedArticle.Slug));
                break;
            case TeacherProfileLanguage language:
                var profile = language.TeacherProfile ?? context.Set<TeacherProfile>().Find(language.TeacherProfileId);
                if (profile is not null) CollectTeacher(profile, null, paths);
                break;
            case ClassEnrollment enrollment:
                CollectClassId(context, enrollment.ClassId, paths);
                break;
            case WaitlistEntry waitlist:
                CollectClassId(context, waitlist.ClassId, paths);
                break;
            case Course course:
                CollectCourse(course, original, paths);
                break;
            case Class cls:
                CollectClass(cls, original, paths);
                break;
            case ClassSchedule schedule:
                CollectClassId(context, schedule.ClassId, paths);
                break;
            case ClassSessionOccurrence occurrence:
                CollectClassId(context, occurrence.ClassId, paths);
                break;
            case FeePlan fee:
                CollectFee(context, fee, original, paths);
                break;
            case Article article:
                CollectArticle(article, original, paths);
                break;
            case GrammarLesson lesson:
                CollectGrammar(lesson, original, paths);
                break;
            case VocabularyWord word:
                if (word.IsPublished && !word.IsDeleted || original is not null && Flag(original, "IsPublished") && !Flag(original, "IsDeleted"))
                    paths.Add(IndexNowPaths.Vocabulary);
                break;
            case ContentLanguage:
                paths.Add(IndexNowPaths.Vocabulary);
                paths.Add(IndexNowPaths.Grammar);
                break;
            case TeacherProfile teacherProfile:
                CollectTeacher(teacherProfile, original, paths);
                break;
            case Faq faq:
                if (WasOrIsPublic(faq, original))
                    paths.Add(IndexNowPaths.Faq);
                break;
            case LibraryItem item:
                CollectLibrary(item, original, paths);
                break;
            case AnnouncementBar:
                paths.Add(IndexNowPaths.Home);
                break;
            case AcademicTerm term:
                paths.Add(IndexNowPaths.Courses);
                paths.Add(IndexNowPaths.Schedule);
                if (term.Id > 0)
                    foreach (var id in context.Set<Class>().Where(x => x.TermId == term.Id && x.IsActive).Select(x => x.CourseId).Distinct().ToArray())
                        paths.Add(IndexNowPaths.Course(id));
                break;
        }
    }

    private static void CollectCourse(Course course, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = course.IsActive && !course.IsDeleted;
        var wasPublic = original is null ? nowPublic : Flag(original, "IsActive") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        paths.Add(IndexNowPaths.Courses);
        paths.Add(IndexNowPaths.Schedule);
        if (course.Id > 0) paths.Add(IndexNowPaths.Course(course.Id));
        else if (nowPublic && original is null) paths.Add(IndexNowOutboxMessage.PendingCourseCodePrefix + course.Code);
    }

    private static void CollectClass(Class cls, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = cls.IsActive && !cls.IsDeleted;
        var wasPublic = original is null ? nowPublic : Flag(original, "IsActive") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        paths.Add(IndexNowPaths.Courses);
        paths.Add(IndexNowPaths.Schedule);
        var courseId = cls.CourseId > 0 ? cls.CourseId : Int(original, "CourseId");
        if (courseId > 0) paths.Add(IndexNowPaths.Course(courseId));
        var previousCourse = Int(original, "CourseId");
        if (previousCourse > 0 && previousCourse != courseId) paths.Add(IndexNowPaths.Course(previousCourse));
    }

    private static void CollectClassId(DbContext context, int classId, HashSet<string> paths)
    {
        if (classId <= 0) return;
        var courseId = context.Set<Class>().Local.FirstOrDefault(c => c.Id == classId)?.CourseId
            ?? context.Set<Class>().AsNoTracking().Where(c => c.Id == classId).Select(c => c.CourseId).FirstOrDefault();
        paths.Add(IndexNowPaths.Schedule);
        paths.Add(IndexNowPaths.Courses);
        if (courseId > 0) paths.Add(IndexNowPaths.Course(courseId));
    }

    private static void CollectFee(DbContext context, FeePlan fee, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        paths.Add(IndexNowPaths.Courses);
        paths.Add(IndexNowPaths.Schedule);
        var courseId = fee.CourseId ?? Int(original, "CourseId");
        if (courseId > 0) paths.Add(IndexNowPaths.Course(courseId));
        var previousCourse = Int(original, "CourseId");
        if (previousCourse > 0) paths.Add(IndexNowPaths.Course(previousCourse));
        var previousClass = Int(original, "ClassId");
        if (previousClass > 0) CollectClassId(context, previousClass, paths);
        var classId = fee.ClassId ?? Int(original, "ClassId");
        if (classId > 0) CollectClassId(context, classId, paths);
    }

    private static void CollectArticle(Article article, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = article.IsPublished && !article.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsPublished") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        var previousSlug = original is null ? null : original.GetValueOrDefault("Slug") as string;
        if (wasPublic && !string.IsNullOrWhiteSpace(previousSlug))
            paths.Add(IndexNowPaths.Article(previousSlug));
        if (nowPublic) paths.Add(IndexNowPaths.Article(article.Slug));
    }

    private static void CollectGrammar(GrammarLesson lesson, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = lesson.IsPublished && !lesson.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsPublished") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        var previousSlug = original is null ? null : original.GetValueOrDefault("Slug") as string;
        if (wasPublic && !string.IsNullOrWhiteSpace(previousSlug))
            paths.Add(IndexNowPaths.GrammarLesson(previousSlug));
        if (nowPublic) paths.Add(IndexNowPaths.GrammarLesson(lesson.Slug));
    }

    private static void CollectTeacher(TeacherProfile profile, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = profile.IsPublished && !profile.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsPublished") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        paths.Add(IndexNowPaths.Teachers);
        paths.Add(IndexNowPaths.Courses);
        paths.Add(IndexNowPaths.Home);
        if (profile.Id > 0) paths.Add(IndexNowPaths.Teacher(profile.Id));
        else if (nowPublic && original is null) paths.Add(IndexNowOutboxMessage.PendingTeacherUserPrefix + profile.UserId);
    }

    private static void CollectTeacherByUserId(DbContext context, int userId, HashSet<string> paths)
    {
        if (userId <= 0) return;
        var profile = context.Set<TeacherProfile>().Local.FirstOrDefault(x => x.UserId == userId && x.IsPublished)
            ?? context.Set<TeacherProfile>().FirstOrDefault(x => x.UserId == userId && x.IsPublished);
        if (profile is not null) CollectTeacher(profile, null, paths);
    }

    private static void CollectLibrary(LibraryItem item, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = item.IsPublic && !item.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsPublic") && !Flag(original, "IsDeleted");
        if (nowPublic || wasPublic) paths.Add(IndexNowPaths.Library);
    }

    private static bool WasOrIsPublic(Faq faq, Dictionary<string, object?>? original)
    {
        var nowPublic = faq.IsActive && !faq.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsActive") && !Flag(original, "IsDeleted");
        return nowPublic || wasPublic || original is null && nowPublic;
    }

    private static bool Flag(Dictionary<string, object?> values, string name) =>
        values.TryGetValue(name, out var value) && value is true;

    private static int Int(Dictionary<string, object?>? values, string name) =>
        values is not null && values.TryGetValue(name, out var value) && value is int number ? number : 0;

}
