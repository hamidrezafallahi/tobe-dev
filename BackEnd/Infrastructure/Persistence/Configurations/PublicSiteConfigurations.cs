using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public class TeacherProfileConfiguration : IEntityTypeConfiguration<TeacherProfile>
{
    public void Configure(EntityTypeBuilder<TeacherProfile> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("TeacherProfiles");
        builder.Property(x => x.Headline).HasMaxLength(TeacherProfile.HeadlineMaxLength);
        builder.Property(x => x.Bio).HasMaxLength(TeacherProfile.BioMaxLength);
        builder.Property(x => x.TeachingStyle).HasMaxLength(TeacherProfile.TeachingStyleMaxLength);
        builder.Property(x => x.PhotoUrl).HasMaxLength(TeacherProfile.PhotoUrlMaxLength);
        builder.Property(x => x.IntroVideoUrl).HasMaxLength(TeacherProfile.IntroVideoUrlMaxLength);
        builder.Property(x => x.TeachingModes).HasConversion<int>().IsRequired();
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.UserId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.IsPublished, x.SortOrder });
        builder.HasMany(x => x.Languages).WithOne(l => l.TeacherProfile).HasForeignKey(l => l.TeacherProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class TeacherProfileLanguageConfiguration : IEntityTypeConfiguration<TeacherProfileLanguage>
{
    public void Configure(EntityTypeBuilder<TeacherProfileLanguage> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("TeacherProfileLanguages");
        builder.Property(x => x.Language).HasMaxLength(TeacherProfileLanguage.LanguageMaxLength).IsRequired();
        builder.Property(x => x.Levels).HasMaxLength(200).IsRequired();
        builder.Ignore(x => x.LevelList);
        builder.HasIndex(x => x.TeacherProfileId);
    }
}

public class CoursePublicProfileConfiguration : IEntityTypeConfiguration<CoursePublicProfile>
{
    public void Configure(EntityTypeBuilder<CoursePublicProfile> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("CoursePublicProfiles");
        builder.Property(x => x.Language).HasMaxLength(CoursePublicProfile.LanguageMaxLength).IsRequired();
        builder.Property(x => x.ShortDescription).HasMaxLength(CoursePublicProfile.ShortDescriptionMaxLength);
        builder.Property(x => x.Description).HasMaxLength(CoursePublicProfile.DescriptionMaxLength);
        builder.Property(x => x.Highlights).HasMaxLength(CoursePublicProfile.HighlightsMaxLength);
        builder.Property(x => x.Audience).HasMaxLength(CoursePublicProfile.AudienceMaxLength);
        builder.Property(x => x.ImageUrl).HasMaxLength(CoursePublicProfile.ImageUrlMaxLength);
        builder.Property(x => x.TeachingModes).HasConversion<int>().IsRequired();
        builder.Ignore(x => x.HighlightList);
        builder.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.CourseId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.IsPublished, x.SortOrder });
    }
}

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Reviews");
        builder.Property(x => x.TargetType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.AuthorDisplayName).HasMaxLength(Review.AuthorNameMaxLength).IsRequired();
        builder.Property(x => x.Comment).HasMaxLength(Review.CommentMaxLength).IsRequired();
        builder.Property(x => x.ModerationNote).HasMaxLength(Review.ModerationNoteMaxLength);
        builder.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.TargetType, x.TeacherUserId, x.Status });
        builder.HasIndex(x => new { x.AuthorUserId, x.TargetType, x.TeacherUserId });
        builder.HasIndex(x => x.CreatedAt);
    }
}

public class PlacementRequestConfiguration : IEntityTypeConfiguration<PlacementRequest>
{
    public void Configure(EntityTypeBuilder<PlacementRequest> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("PlacementRequests");
        builder.Property(x => x.FirstName).HasMaxLength(PlacementRequest.NameMaxLength).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(PlacementRequest.NameMaxLength).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(PlacementRequest.EmailMaxLength);
        builder.Property(x => x.Language).HasMaxLength(PlacementRequest.LanguageMaxLength).IsRequired();
        builder.Property(x => x.CurrentLevel).HasMaxLength(PlacementRequest.LevelMaxLength);
        builder.Property(x => x.PreferredMode).HasConversion<int>().IsRequired();
        builder.Property(x => x.PreferredTime).HasMaxLength(PlacementRequest.PreferredTimeMaxLength);
        builder.Property(x => x.Notes).HasMaxLength(PlacementRequest.NotesMaxLength);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.StaffNote).HasMaxLength(PlacementRequest.StaffNoteMaxLength);
        builder.Property(x => x.SmsStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SmsError).HasMaxLength(PlacementRequest.SmsErrorMaxLength);
        builder.Ignore(x => x.FullName);
        builder.HasOne<CourseClass>().WithMany().HasForeignKey(x => x.RequestedClassId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.Phone);
    }
}
