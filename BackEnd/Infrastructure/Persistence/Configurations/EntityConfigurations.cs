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
    }
}

public class ClassEnrollmentConfiguration : IEntityTypeConfiguration<ClassEnrollment>
{
    public void Configure(EntityTypeBuilder<ClassEnrollment> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.HasIndex(x => new { x.ClassId, x.StudentUserId });
        builder.HasOne(x => x.Class).WithMany(c => c.Enrollments).HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentUserId)
            .OnDelete(DeleteBehavior.Restrict);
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
