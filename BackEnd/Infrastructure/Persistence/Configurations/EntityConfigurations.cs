using LanguageInstitute.Domain.Entities;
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
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.Property(x => x.PasswordHash).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(30);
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

public class CourseClassConfiguration : IEntityTypeConfiguration<CourseClass>
{
    public void Configure(EntityTypeBuilder<CourseClass> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("CourseClasses");
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Level).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Capacity).HasDefaultValue(10);
        builder.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherUserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Term).WithMany().HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.TermId);
        builder.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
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

public class LiveSessionConfiguration : IEntityTypeConfiguration<LiveSession>
{
    public void Configure(EntityTypeBuilder<LiveSession> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.RoomCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.MaxParticipants).HasDefaultValue(10);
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
        builder.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class GrammarLessonConfiguration : IEntityTypeConfiguration<GrammarLesson>
{
    public void Configure(EntityTypeBuilder<GrammarLesson> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(220).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Level).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PdfPath).HasMaxLength(500);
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

public class AcademicProgramConfiguration : IEntityTypeConfiguration<AcademicProgram>
{
    public void Configure(EntityTypeBuilder<AcademicProgram> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Programs");
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.Description).HasMaxLength(1000);
    }
}

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Courses");
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.LevelCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.DefaultCapacity).HasDefaultValue(10);
        builder.Property(x => x.DefaultDurationMinutes).HasDefaultValue(90);
        builder.Property(x => x.SyllabusSummary).HasMaxLength(2000);
        builder.HasIndex(x => new { x.ProgramId, x.Name }).IsUnique();
        builder.HasOne(x => x.Program).WithMany(p => p.Courses).HasForeignKey(x => x.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
