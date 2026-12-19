using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

internal static class BaseEntityConfig
{
    public static void ConfigureBase<T>(EntityTypeBuilder<T> builder) where T : BaseEntity
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.HasIndex(x => x.IsDeleted);
        builder.Ignore(x => x.DomainEvents);
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Name).HasMaxLength(50).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired(false);
        builder.HasIndex(x => x.Email).HasFilter("\"IsDeleted\" = false AND \"Email\" IS NOT NULL");
        builder.Property(x => x.Username).HasMaxLength(64);
        builder.HasIndex(x => x.Username).IsUnique().HasFilter("\"IsDeleted\" = false AND \"Username\" IS NOT NULL");
        builder.Property(x => x.PasswordHash).IsRequired();
        builder.Ignore(x => x.FullName);
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(16).IsRequired();
        builder.Property(x => x.IsForeignNational).IsRequired();
        builder.HasIndex(x => x.Phone).HasFilter("\"IsDeleted\" = false AND \"Phone\" IS NOT NULL");
        builder.Property(x => x.MustChangePassword).HasDefaultValue(false);
        builder.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Token).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ClassConfiguration : IEntityTypeConfiguration<Class>
{
    public void Configure(EntityTypeBuilder<Class> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Classes");
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Level).HasMaxLength(50).IsRequired();
        builder.Property(x => x.SyllabusSummary).HasMaxLength(2000);
        builder.Property(x => x.Capacity).HasDefaultValue(10);
        builder.Property(x => x.DeliveryMode).HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(ClassDeliveryMode.Online).IsRequired();
        builder.Property(x => x.Format).HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(ClassFormat.Group).IsRequired();
        builder.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherUserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Term).WithMany().HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.TermId);
        builder.HasOne(x => x.Course).WithMany(c => c.Classes).HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict).IsRequired();
        builder.HasIndex(x => x.CourseId);
    }
}

public class ClassEnrollmentConfiguration : IEntityTypeConfiguration<ClassEnrollment>
{
    public void Configure(EntityTypeBuilder<ClassEnrollment> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.HasIndex(x => new { x.ClassId, x.StudentUserId }).IsUnique();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.EnrolledAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasOne(x => x.Class).WithMany(c => c.Enrollments).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.StatusChanges).WithOne(c => c.Enrollment).HasForeignKey(c => c.EnrollmentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.Status);
    }
}

public class EnrollmentStatusChangeConfiguration : IEntityTypeConfiguration<EnrollmentStatusChange>
{
    public void Configure(EntityTypeBuilder<EnrollmentStatusChange> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("EnrollmentStatusChanges");
        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.ChangedAt).IsRequired();
        builder.HasIndex(x => x.EnrollmentId);
    }
}

public class ClassScheduleConfiguration : IEntityTypeConfiguration<ClassSchedule>
{
    public void Configure(EntityTypeBuilder<ClassSchedule> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.RoomOrOnlineNote).HasMaxLength(200);
        builder.Property(x => x.RecurringDescription).HasMaxLength(300);
        builder.HasOne(x => x.Class).WithMany(c => c.Schedules).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ClassSessionOccurrenceConfiguration : IEntityTypeConfiguration<ClassSessionOccurrence>
{
    public void Configure(EntityTypeBuilder<ClassSessionOccurrence> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassSessionOccurrences");
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TitleOverride).HasMaxLength(200);
        builder.HasIndex(x => new { x.ClassId, x.StartsAtUtc }).IsUnique();
        builder.HasIndex(x => x.ClassId);
        builder.HasOne(x => x.Class).WithMany(c => c.Occurrences).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.SourceSchedule).WithMany().HasForeignKey(x => x.SourceScheduleId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("AttendanceRecords");
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Source).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.MarkedAt).IsRequired();
        // INV-50: one AttendanceRecord per (Occurrence, Student)
        builder.HasIndex(x => new { x.OccurrenceId, x.StudentUserId }).IsUnique();
        builder.HasIndex(x => x.OccurrenceId);
        builder.HasOne(x => x.Occurrence).WithMany(o => o.AttendanceRecords).HasForeignKey(x => x.OccurrenceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class LiveSessionConfiguration : IEntityTypeConfiguration<LiveSession>
{
    public void Configure(EntityTypeBuilder<LiveSession> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.RoomCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.MaxParticipants).HasDefaultValue(10);
        builder.Property(x => x.RecordingPath).HasMaxLength(500);
        builder.Property(x => x.RecordingFailureReason).HasMaxLength(500);
        builder.Property(x => x.Topic).HasMaxLength(LiveSession.TopicMaxLength);
        builder.Property(x => x.PublicJoinToken).HasMaxLength(LiveSession.PublicTokenLength);
        builder.HasIndex(x => x.PublicJoinToken).IsUnique();
        builder.HasOne(x => x.Class).WithMany(c => c.LiveSessions).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class LiveSessionParticipantConfiguration : IEntityTypeConfiguration<LiveSessionParticipant>
{
    public void Configure(EntityTypeBuilder<LiveSessionParticipant> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.HasOne(x => x.LiveSession).WithMany(s => s.Participants).HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class LibraryItemConfiguration : IEntityTypeConfiguration<LibraryItem>
{
    public void Configure(EntityTypeBuilder<LibraryItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.FilePath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.MimeType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Level).HasMaxLength(20);
        builder.Property(x => x.PlaybackPath).HasMaxLength(LibraryItem.PlaybackPathMaxLength);
        builder.Property(x => x.PlaybackMimeType).HasMaxLength(100);
        // The background converter looks for audio/video still to check.
        builder.HasIndex(x => new { x.PlaybackStatus, x.MediaType });
        builder.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class GrammarLessonConfiguration : IEntityTypeConfiguration<GrammarLesson>
{
    public void Configure(EntityTypeBuilder<GrammarLesson> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.LanguageId).HasDefaultValue(ContentLanguage.EnglishId);
        builder.HasOne<ContentLanguage>().WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(220).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Level).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PdfPath).HasMaxLength(500);
        builder.HasOne(x => x.RelatedCourse).WithMany().HasForeignKey(x => x.RelatedCourseId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Articles");

        builder.Property(x => x.IntegrationClient).HasMaxLength(128);
        builder.Property(x => x.IntegrationDraftKey).HasMaxLength(128);
        builder.Property(x => x.IntegrationContentId).HasMaxLength(128);
        builder.Property(x => x.IntegrationIntentId).HasMaxLength(128);
        builder.Property(x => x.IntegrationContentHash).HasMaxLength(64);
        builder.Property(x => x.IntegrationRequestHash).HasMaxLength(64);
        builder.Property(x => x.IntegrationSnapshotHash).HasMaxLength(64);
        builder.Property(x => x.IntegrationPublishKey).HasMaxLength(128);
        builder.Property(x => x.IntegrationApprovalId).HasMaxLength(128);
        builder.Property(x => x.IntegrationPublishHash).HasMaxLength(64);
        builder.Property(x => x.IntegrationPublicUrl).HasMaxLength(2048);
        builder.Property(x => x.IntegrationImportedSlug).HasMaxLength(200);
        builder.Property(x => x.IntegrationUnpublishedAt).HasColumnType("timestamp without time zone");
        builder.Property(x => x.IntegrationPublishKey).IsConcurrencyToken();
        builder.HasIndex(x => new { x.IntegrationClient, x.IntegrationDraftKey }).IsUnique();
        builder.HasIndex(x => new { x.IntegrationClient, x.IntegrationPublishKey }).IsUnique();
        builder.HasIndex(x => new { x.IntegrationClient, x.IntegrationApprovalId }).IsUnique();
        builder.HasIndex(x => new { x.IntegrationClient, x.IntegrationContentId, x.IntegrationRevision }).IsUnique();

        // ===== Persian =====
        builder.Property(x => x.TitleFa).HasMaxLength(Article.TitleMaxLength).IsRequired();
        builder.Property(x => x.IntroFa).HasMaxLength(Article.IntroMaxLength).IsRequired();
        builder.Property(x => x.ContentFa).HasColumnType("text").IsRequired();
        builder.Property(x => x.ConclusionFa).HasMaxLength(Article.ConclusionMaxLength).IsRequired();
        builder.Property(x => x.ExcerptFa).HasMaxLength(Article.ExcerptMaxLength);
        builder.Property(x => x.MetaDescriptionFa).HasMaxLength(Article.MetaDescriptionMaxLength);
        builder.Property(x => x.MetaKeywordsFa).HasMaxLength(Article.MetaKeywordsMaxLength);

        // ===== English =====
        builder.Property(x => x.TitleEn).HasMaxLength(Article.TitleMaxLength).IsRequired(false);
        builder.Property(x => x.IntroEn).HasMaxLength(Article.IntroMaxLength).IsRequired(false);
        builder.Property(x => x.ContentEn).HasColumnType("text").IsRequired(false);
        builder.Property(x => x.ConclusionEn).HasMaxLength(Article.ConclusionMaxLength).IsRequired(false);
        builder.Property(x => x.ExcerptEn).HasMaxLength(Article.ExcerptMaxLength);
        builder.Property(x => x.MetaDescriptionEn).HasMaxLength(Article.MetaDescriptionMaxLength);
        builder.Property(x => x.MetaKeywordsEn).HasMaxLength(Article.MetaKeywordsMaxLength);

        // ===== Other =====
        builder.Property(x => x.Slug).HasMaxLength(Article.SlugMaxLength).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.ThumbnailFile).HasMaxLength(Article.ThumbnailMaxLength);
        builder.HasIndex(x => new { x.IsPublished, x.PublishedAt });

        builder.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.ArticleTags).WithOne(x => x.Article).HasForeignKey(x => x.ArticleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Tags");
        builder.Property(x => x.Name).HasMaxLength(Tag.NameMaxLength).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(Tag.SlugMaxLength).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
    }
}

public class ArticleTagConfiguration : IEntityTypeConfiguration<ArticleTag>
{
    public void Configure(EntityTypeBuilder<ArticleTag> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ArticleTags");
        builder.HasIndex(x => new { x.ArticleId, x.TagId }).IsUnique();
        builder.HasOne(x => x.Tag).WithMany(t => t.ArticleTags).HasForeignKey(x => x.TagId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        builder.HasOne(x => x.LiveSession).WithMany(s => s.ChatMessages).HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClassMaterialConfiguration : IEntityTypeConfiguration<ClassMaterial>
{
    public void Configure(EntityTypeBuilder<ClassMaterial> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.HasIndex(x => new { x.ClassId, x.LibraryItemId }).IsUnique();
        builder.HasOne(x => x.Class).WithMany(c => c.Materials).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.LibraryItem).WithMany(i => i.ClassMaterials).HasForeignKey(x => x.LibraryItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClassModuleConfiguration : IEntityTypeConfiguration<ClassModule>
{
    public void Configure(EntityTypeBuilder<ClassModule> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassModules");
        builder.Property(x => x.Title).HasMaxLength(ClassModule.TitleMaxLength).IsRequired();
        builder.HasOne(x => x.Class).WithMany(c => c.Modules).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.ClassId, x.SortOrder }).IsUnique();
    }
}

public class ClassModuleItemConfiguration : IEntityTypeConfiguration<ClassModuleItem>
{
    public void Configure(EntityTypeBuilder<ClassModuleItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassModuleItems");
        builder.Property(x => x.ContentType).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(x => x.Module).WithMany(m => m.Items).HasForeignKey(x => x.ModuleId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.LibraryItem).WithMany().HasForeignKey(x => x.LibraryItemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.GrammarLesson).WithMany().HasForeignKey(x => x.GrammarLessonId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Title).HasMaxLength(ClassModuleItem.TitleMaxLength);
        builder.Property(x => x.Url).HasMaxLength(ClassModuleItem.UrlMaxLength);
        builder.HasIndex(x => new { x.ModuleId, x.SortOrder }).IsUnique();
        builder.HasIndex(x => new { x.ModuleId, x.LibraryItemId })
            .IsUnique()
            .HasFilter("\"LibraryItemId\" IS NOT NULL");
        builder.HasIndex(x => new { x.ModuleId, x.GrammarLessonId })
            .IsUnique()
            .HasFilter("\"GrammarLessonId\" IS NOT NULL");
    }
}

public class ClassAssignmentConfiguration : IEntityTypeConfiguration<ClassAssignment>
{
    public void Configure(EntityTypeBuilder<ClassAssignment> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassAssignments");
        builder.Property(x => x.Title).HasMaxLength(ClassAssignment.TitleMaxLength).IsRequired();
        builder.Property(x => x.Instructions).HasMaxLength(ClassAssignment.InstructionsMaxLength);
        builder.Property(x => x.SubmissionType).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(x => x.Class).WithMany(c => c.Assignments).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Module).WithMany().HasForeignKey(x => x.ModuleId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.CreatedByTeacher).WithMany().HasForeignKey(x => x.CreatedByTeacherUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ClassId, x.DueAtUtc });
    }
}

public class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("AssignmentSubmissions");
        builder.Property(x => x.BodyText).HasMaxLength(AssignmentSubmission.BodyTextMaxLength);
        builder.Property(x => x.FilePath).HasMaxLength(AssignmentSubmission.FilePathMaxLength);
        builder.Property(x => x.OriginalFileName).HasMaxLength(AssignmentSubmission.OriginalFileNameMaxLength);
        builder.Property(x => x.LinkUrl).HasMaxLength(AssignmentSubmission.LinkUrlMaxLength);
        builder.Property(x => x.Feedback).HasMaxLength(AssignmentSubmission.FeedbackMaxLength);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(x => x.Assignment).WithMany(a => a.Submissions).HasForeignKey(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.GradedBy).WithMany().HasForeignKey(x => x.GradedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.AssignmentId, x.StudentUserId }).IsUnique();
        builder.HasIndex(x => new { x.AssignmentId, x.Status });
    }
}

public class AcademicTermConfiguration : IEntityTypeConfiguration<AcademicTerm>
{
    public void Configure(EntityTypeBuilder<AcademicTerm> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
    }
}

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Courses");
        builder.Property(x => x.Name).HasMaxLength(Course.NameMaxLength).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(Course.CodeMaxLength).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(Course.DescriptionMaxLength);
        builder.HasIndex(x => x.Name).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasMany(x => x.Classes).WithOne(x => x.Course).HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PlacementTestConfiguration : IEntityTypeConfiguration<PlacementTest>
{
    public void Configure(EntityTypeBuilder<PlacementTest> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementTests");
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.LevelScale).HasMaxLength(20).IsRequired();
    }
}

public class PlacementQuestionConfiguration : IEntityTypeConfiguration<PlacementQuestion>
{
    public void Configure(EntityTypeBuilder<PlacementQuestion> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementQuestions");
        builder.Property(x => x.Prompt).HasMaxLength(1000).IsRequired();
        builder.HasOne(x => x.Test).WithMany(t => t.Questions).HasForeignKey(x => x.TestId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TestId, x.SortOrder });
    }
}

public class PlacementChoiceConfiguration : IEntityTypeConfiguration<PlacementChoice>
{
    public void Configure(EntityTypeBuilder<PlacementChoice> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementChoices");
        builder.Property(x => x.Text).HasMaxLength(500).IsRequired();
        builder.HasOne(x => x.Question).WithMany(q => q.Choices).HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PlacementAttemptConfiguration : IEntityTypeConfiguration<PlacementAttempt>
{
    public void Configure(EntityTypeBuilder<PlacementAttempt> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementAttempts");
        builder.Property(x => x.RecommendedLevel).HasMaxLength(20);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.TestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.TestId);
    }
}

public class PlacementAttemptAnswerConfiguration : IEntityTypeConfiguration<PlacementAttemptAnswer>
{
    public void Configure(EntityTypeBuilder<PlacementAttemptAnswer> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementAttemptAnswers");
        builder.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
        builder.HasOne(x => x.Attempt).WithMany(a => a.Answers).HasForeignKey(x => x.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ClassAnnouncementConfiguration : IEntityTypeConfiguration<ClassAnnouncement>
{
    public void Configure(EntityTypeBuilder<ClassAnnouncement> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassAnnouncements");
        builder.Property(x => x.Title).HasMaxLength(ClassAnnouncement.TitleMaxLength).IsRequired()
            .HasDefaultValue(ClassAnnouncement.DefaultTitle);
        builder.Property(x => x.Body).HasMaxLength(ClassAnnouncement.BodyMaxLength).IsRequired();
        builder.HasOne(x => x.Class).WithMany(c => c.Announcements).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ClassId, x.PublishedAt });
    }
}

public class NotificationBroadcastConfiguration : IEntityTypeConfiguration<NotificationBroadcast>
{
    public void Configure(EntityTypeBuilder<NotificationBroadcast> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("NotificationBroadcasts");
        builder.Property(x => x.Audience).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TargetName).HasMaxLength(NotificationBroadcast.TargetNameMaxLength);
        builder.Property(x => x.Title).HasMaxLength(NotificationBroadcast.TitleMaxLength).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(NotificationBroadcast.BodyMaxLength).IsRequired();
        builder.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.PublishedAt);
    }
}

public class InAppNotificationConfiguration : IEntityTypeConfiguration<InAppNotification>
{
    public void Configure(EntityTypeBuilder<InAppNotification> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("InAppNotifications");
        builder.Property(x => x.TemplateKey).HasMaxLength(InAppNotification.TemplateKeyMaxLength).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(InAppNotification.TitleMaxLength).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(InAppNotification.BodyMaxLength).IsRequired();
        builder.Property(x => x.PayloadJson).HasMaxLength(InAppNotification.PayloadMaxLength);
        builder.Property(x => x.RelatedEntityType).HasMaxLength(InAppNotification.RelatedEntityTypeMaxLength).IsRequired();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.TemplateKey, x.RelatedEntityType, x.RelatedEntityId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.ReadAt, x.SentAt });
    }
}

public class WebPushSubscriptionConfiguration : IEntityTypeConfiguration<WebPushSubscription>
{
    public void Configure(EntityTypeBuilder<WebPushSubscription> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("WebPushSubscriptions");
        builder.Property(x => x.Endpoint).HasMaxLength(WebPushSubscription.EndpointMaxLength).IsRequired();
        builder.Property(x => x.P256dh).HasMaxLength(WebPushSubscription.KeyMaxLength).IsRequired();
        builder.Property(x => x.Auth).HasMaxLength(WebPushSubscription.KeyMaxLength).IsRequired();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.Endpoint).IsUnique();
        builder.HasIndex(x => x.UserId);
    }
}

public class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("NotificationPreferences");
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.Category }).IsUnique();
    }
}

public class EmailNotificationLogConfiguration : IEntityTypeConfiguration<EmailNotificationLog>
{
    public void Configure(EntityTypeBuilder<EmailNotificationLog> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("EmailNotificationLogs");
        builder.Property(x => x.TemplateKey).HasMaxLength(EmailNotificationLog.TemplateKeyMaxLength).IsRequired();
        builder.Property(x => x.RelatedEntityType).HasMaxLength(EmailNotificationLog.RelatedEntityTypeMaxLength).IsRequired();
        builder.Property(x => x.ToEmail).HasMaxLength(EmailNotificationLog.ToEmailMaxLength).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(EmailNotificationLog.SubjectMaxLength).IsRequired();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.TemplateKey, x.RelatedEntityType, x.RelatedEntityId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.SentAt });
    }
}

public class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("WaitlistEntries");
        builder.HasOne(x => x.Class).WithMany(c => c.WaitlistEntries).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ClassId, x.StudentUserId }).IsUnique();
        builder.HasIndex(x => new { x.ClassId, x.Status, x.Position });
    }
}

public class ClassQuizConfiguration : IEntityTypeConfiguration<ClassQuiz>
{
    public void Configure(EntityTypeBuilder<ClassQuiz> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ClassQuizzes");
        builder.Property(x => x.Title).HasMaxLength(ClassQuiz.TitleMaxLength).IsRequired();
        builder.HasOne(x => x.Class).WithMany(c => c.Quizzes).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.CreatedByTeacher).WithMany().HasForeignKey(x => x.CreatedByTeacherUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ClassId, x.IsPublished });
    }
}

public class QuizQuestionConfiguration : IEntityTypeConfiguration<QuizQuestion>
{
    public void Configure(EntityTypeBuilder<QuizQuestion> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuizQuestions");
        builder.Property(x => x.Prompt).HasMaxLength(QuizQuestion.PromptMaxLength).IsRequired();
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(x => x.Quiz).WithMany(q => q.Questions).HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.BankItem).WithMany().HasForeignKey(x => x.BankItemId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => new { x.QuizId, x.SortOrder });
        builder.HasIndex(x => new { x.QuizId, x.BankItemId }).IsUnique();
    }
}

public class QuizChoiceConfiguration : IEntityTypeConfiguration<QuizChoice>
{
    public void Configure(EntityTypeBuilder<QuizChoice> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuizChoices");
        builder.Property(x => x.Text).HasMaxLength(QuizChoice.TextMaxLength).IsRequired();
        builder.HasOne(x => x.Question).WithMany(q => q.Choices).HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.QuestionId, x.SortOrder });
    }
}

public class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
{
    public void Configure(EntityTypeBuilder<QuizAttempt> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuizAttempts");
        builder.HasOne(x => x.Quiz).WithMany(q => q.Attempts).HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.QuizId, x.StudentUserId }).IsUnique();
    }
}

public class QuizAttemptAnswerConfiguration : IEntityTypeConfiguration<QuizAttemptAnswer>
{
    public void Configure(EntityTypeBuilder<QuizAttemptAnswer> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuizAttemptAnswers");
        builder.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
        builder.HasOne(x => x.Attempt).WithMany(a => a.Answers).HasForeignKey(x => x.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class QuestionBankItemConfiguration : IEntityTypeConfiguration<QuestionBankItem>
{
    public void Configure(EntityTypeBuilder<QuestionBankItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuestionBankItems");
        builder.Property(x => x.Prompt).HasMaxLength(QuestionBankItem.PromptMaxLength).IsRequired();
        builder.Property(x => x.LevelCode).HasMaxLength(QuestionBankItem.LevelCodeMaxLength).IsRequired();
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.LevelCode);
    }
}

public class QuestionBankChoiceConfiguration : IEntityTypeConfiguration<QuestionBankChoice>
{
    public void Configure(EntityTypeBuilder<QuestionBankChoice> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("QuestionBankChoices");
        builder.Property(x => x.Text).HasMaxLength(QuestionBankChoice.TextMaxLength).IsRequired();
        builder.HasOne(x => x.BankItem).WithMany(i => i.Choices).HasForeignKey(x => x.BankItemId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.BankItemId, x.SortOrder });
    }
}

public class GradebookWeightPolicyConfiguration : IEntityTypeConfiguration<GradebookWeightPolicy>
{
    public void Configure(EntityTypeBuilder<GradebookWeightPolicy> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("GradebookWeightPolicies");
        builder.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ClassId).IsUnique();
        builder.HasIndex(x => x.CourseId).IsUnique();
    }
}

public class FeePlanConfiguration : IEntityTypeConfiguration<FeePlan>
{
    public void Configure(EntityTypeBuilder<FeePlan> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("FeePlans", table => table.HasCheckConstraint(
            "CK_FeePlans_Scope",
            "(\"CourseId\" IS NOT NULL AND \"ClassId\" IS NULL) OR (\"CourseId\" IS NULL AND \"ClassId\" IS NOT NULL)"));
        builder.Property(x => x.Title).HasMaxLength(FeePlan.TitleMaxLength).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Class).WithMany().HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Term).WithMany().HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ClassId).IsUnique()
            .HasFilter("\"ClassId\" IS NOT NULL AND \"IsDeleted\" = false");
        builder.HasIndex(x => new { x.CourseId, x.TermId }).IsUnique()
            .HasFilter("\"CourseId\" IS NOT NULL AND \"IsDeleted\" = false");
    }
}

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Invoices");
        builder.Ignore(x => x.NetAmount);
        builder.Ignore(x => x.PaidAmount);
        builder.Ignore(x => x.RemainingAmount);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 2).IsRequired();
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Enrollment).WithMany().HasForeignKey(x => x.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.LineItems).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.LineItems).HasField("_lineItems").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Payments).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Payments).HasField("_payments").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.DiscountChanges).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.DiscountChanges).HasField("_discountChanges")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.CreditNotes).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.CreditNotes).HasField("_creditNotes")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.VoidChanges).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.VoidChanges).HasField("_voidChanges")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => x.EnrollmentId);
        builder.HasIndex(x => x.StudentUserId);
        builder.HasIndex(x => x.Status);
    }
}

public class InvoiceLineItemConfiguration : IEntityTypeConfiguration<InvoiceLineItem>
{
    public void Configure(EntityTypeBuilder<InvoiceLineItem> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("InvoiceLineItems");
        builder.Property(x => x.Description).HasMaxLength(InvoiceLineItem.DescriptionMaxLength).IsRequired();
        builder.Property(x => x.UnitAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.LineTotal).HasPrecision(18, 2).IsRequired();
        builder.HasIndex(x => new { x.InvoiceId, x.SortOrder });
    }
}

public class PaymentRecordConfiguration : IEntityTypeConfiguration<PaymentRecord>
{
    public void Configure(EntityTypeBuilder<PaymentRecord> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PaymentRecords");
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ReferenceCode).HasMaxLength(PaymentRecord.ReferenceMaxLength);
        builder.Property(x => x.GatewayAuthority).HasMaxLength(100);
        builder.Property(x => x.PaidAt).IsRequired();
        builder.HasOne(x => x.ReceivedBy).WithMany().HasForeignKey(x => x.ReceivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.PaidAt);
    }
}

public class InvoiceDiscountChangeConfiguration : IEntityTypeConfiguration<InvoiceDiscountChange>
{
    public void Configure(EntityTypeBuilder<InvoiceDiscountChange> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("InvoiceDiscountChanges");
        builder.Property(x => x.FromAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.ToAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(InvoiceDiscountChange.ReasonMaxLength);
        builder.Property(x => x.ChangedAt).IsRequired();
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.ChangedAt);
    }
}

public class CreditNoteConfiguration : IEntityTypeConfiguration<CreditNote>
{
    public void Configure(EntityTypeBuilder<CreditNote> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("CreditNotes");
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(CreditNote.ReasonMaxLength).IsRequired();
        builder.Property(x => x.IssuedAt).IsRequired();
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.IssuedAt);
    }
}

public class InvoiceVoidChangeConfiguration : IEntityTypeConfiguration<InvoiceVoidChange>
{
    public void Configure(EntityTypeBuilder<InvoiceVoidChange> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("InvoiceVoidChanges");
        builder.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(InvoiceVoidChange.ReasonMaxLength).IsRequired();
        builder.Property(x => x.ChangedAt).IsRequired();
        builder.HasOne(x => x.CreditNote).WithMany().HasForeignKey(x => x.CreditNoteId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.ChangedAt);
        builder.HasIndex(x => x.CreditNoteId);
    }
}

public class OnlinePaymentIntentConfiguration : IEntityTypeConfiguration<OnlinePaymentIntent>
{
    public void Configure(EntityTypeBuilder<OnlinePaymentIntent> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("OnlinePaymentIntents");
        builder.Property(x => x.Authority).HasMaxLength(OnlinePaymentIntent.AuthorityMaxLength).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Authority).IsUnique();
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.Status);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("AuditLogs");
        builder.Property(x => x.Action).HasMaxLength(AuditLog.ActionMaxLength).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(AuditLog.EntityTypeMaxLength).IsRequired();
        builder.Property(x => x.EntityId).IsRequired();
        builder.Property(x => x.BeforeJson).HasColumnType("text");
        builder.Property(x => x.AfterJson).HasColumnType("text");
        builder.Property(x => x.At).IsRequired();
        builder.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.At);
        builder.HasIndex(x => x.Action);
        builder.HasIndex(x => new { x.EntityType, x.EntityId });
        builder.HasIndex(x => x.ActorUserId);
    }
}

public class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Certificates");
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SerialNumber).HasMaxLength(Certificate.SerialMaxLength).IsRequired();
        builder.Property(x => x.PayloadHash).HasMaxLength(Certificate.PayloadHashMaxLength).IsRequired();
        builder.Property(x => x.PdfPath).HasMaxLength(Certificate.PdfPathMaxLength).IsRequired();
        builder.Property(x => x.StudentName).HasMaxLength(Certificate.StudentNameMaxLength).IsRequired();
        builder.Property(x => x.ClassTitle).HasMaxLength(Certificate.ClassTitleMaxLength).IsRequired();
        builder.Property(x => x.IssuedAt).IsRequired();
        builder.HasOne(x => x.Enrollment).WithMany().HasForeignKey(x => x.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.IssuedBy).WithMany().HasForeignKey(x => x.IssuedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SerialNumber).IsUnique();
        builder.HasIndex(x => new { x.EnrollmentId, x.Type }).IsUnique();
        builder.HasIndex(x => x.IssuedAt);
    }
}

public class PaymentProviderSettingConfiguration : IEntityTypeConfiguration<PaymentProviderSetting>
{
    public void Configure(EntityTypeBuilder<PaymentProviderSetting> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PaymentProviderSettings");
        builder.Property(x => x.ProviderKey).HasMaxLength(PaymentProviderSetting.ProviderKeyMaxLength).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.EncryptedSettings).HasColumnType("text");
        builder.Property(x => x.LastCheckStatus).HasMaxLength(PaymentProviderSetting.StatusMaxLength).IsRequired();
        builder.Property(x => x.LastCheckMessage).HasMaxLength(1000);
        builder.HasIndex(x => x.ProviderKey).IsUnique();
    }
}

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PaymentTransactions");
        builder.Property(x => x.ProviderKey).HasMaxLength(PaymentProviderSetting.ProviderKeyMaxLength).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(PaymentTransaction.IdempotencyKeyMaxLength).IsRequired();
        builder.Property(x => x.ProviderReference).HasMaxLength(PaymentTransaction.ReferenceMaxLength);
        builder.Property(x => x.Status).HasMaxLength(PaymentTransaction.StatusMaxLength).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(1000);
        builder.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Intent).WithMany().HasForeignKey(x => x.OnlinePaymentIntentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.Property(x => x.ProviderPayableAmount).HasPrecision(18, 2);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.OnlinePaymentIntentId).IsUnique();
        builder.HasIndex(x => new { x.ProviderKey, x.ProviderReference }).IsUnique();
    }
}
