using System.Runtime.CompilerServices;
using LanguageInstitute.Application.Common.IndexNow;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LanguageInstitute.Infrastructure.Persistence;

public sealed class IndexNowSaveChangesInterceptor(IIndexNowNotifier notifier) : SaveChangesInterceptor
{
    private static readonly ConditionalWeakTable<DbContext, PendingIndexNow> Pending = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CaptureOriginals(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        CaptureOriginals(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        QueueAfterSave(eventData.Context);
        if (eventData.Context?.Database.CurrentTransaction is null)
            FlushAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        QueueAfterSave(eventData.Context);
        await FlushIfNoTransactionAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    internal static PendingIndexNow For(DbContext context) => Pending.GetValue(context, _ => new PendingIndexNow());

    internal async Task FlushAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null || !Pending.TryGetValue(context, out var pending) || pending.Paths.Count == 0)
            return;
        var paths = pending.Paths.ToArray();
        pending.Paths.Clear();
        pending.Originals.Clear();
        await IndexNowPaths.NotifyAsync(notifier, cancellationToken, paths);
    }

    internal static void Discard(DbContext? context)
    {
        if (context is null || !Pending.TryGetValue(context, out var pending))
            return;
        pending.Paths.Clear();
        pending.Originals.Clear();
    }

    private static void CaptureOriginals(DbContext? context)
    {
        if (context is null) return;
        var pending = For(context);
        pending.Originals.Clear();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Modified or EntityState.Deleted))
                continue;
            pending.Originals[entry.Entity] = Snapshot(entry);
        }
    }

    private void QueueAfterSave(DbContext? context)
    {
        if (context is null) return;
        var pending = For(context);
        foreach (var entry in context.ChangeTracker.Entries())
        {
            pending.Originals.TryGetValue(entry.Entity, out var original);
            Collect(context, entry, original, pending.Paths);
        }
    }

    private async Task FlushIfNoTransactionAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context?.Database.CurrentTransaction is null)
            await FlushAsync(context, cancellationToken);
    }

    private static Dictionary<string, object?> Snapshot(EntityEntry entry)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
            values[property.Metadata.Name] = property.OriginalValue;
        return values;
    }

    private static void Collect(DbContext context, EntityEntry entry, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        switch (entry.Entity)
        {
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
            case VocabularyWord:
                paths.Add(IndexNowPaths.Vocabulary);
                break;
            case ContentLanguage:
                paths.Add(IndexNowPaths.Vocabulary);
                paths.Add(IndexNowPaths.Grammar);
                break;
            case TeacherProfile profile:
                CollectTeacher(profile, original, paths);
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
            case AcademicTerm:
                paths.Add(IndexNowPaths.Courses);
                paths.Add(IndexNowPaths.Schedule);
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
        var classId = fee.ClassId ?? Int(original, "ClassId");
        if (classId > 0) CollectClassId(context, classId, paths);
    }

    private static void CollectArticle(Article article, Dictionary<string, object?>? original, HashSet<string> paths)
    {
        var nowPublic = article.IsPublished && !article.IsDeleted;
        var wasPublic = original is not null && Flag(original, "IsPublished") && !Flag(original, "IsDeleted");
        if (!nowPublic && !wasPublic) return;
        paths.Add(IndexNowPaths.Articles);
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
        paths.Add(IndexNowPaths.Grammar);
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
        if (profile.Id > 0) paths.Add(IndexNowPaths.Teacher(profile.Id));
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

    internal sealed class PendingIndexNow
    {
        public HashSet<string> Paths { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<object, Dictionary<string, object?>> Originals { get; } = new(ReferenceEqualityComparer.Instance);
    }
}

public sealed class IndexNowTransactionInterceptor(IndexNowSaveChangesInterceptor saves) : DbTransactionInterceptor
{
    public override void TransactionCommitted(System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData)
    {
        saves.FlushAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        base.TransactionCommitted(transaction, eventData);
    }

    public override async Task TransactionCommittedAsync(
        System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await saves.FlushAsync(eventData.Context, cancellationToken);
        await base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
    }

    public override void TransactionRolledBack(System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData)
    {
        IndexNowSaveChangesInterceptor.Discard(eventData.Context);
        base.TransactionRolledBack(transaction, eventData);
    }

    public override Task TransactionRolledBackAsync(
        System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        IndexNowSaveChangesInterceptor.Discard(eventData.Context);
        return base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
    }
}
