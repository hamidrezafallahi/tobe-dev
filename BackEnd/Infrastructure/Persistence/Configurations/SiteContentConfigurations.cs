using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public class AnnouncementBarConfiguration : IEntityTypeConfiguration<AnnouncementBar>
{
    public void Configure(EntityTypeBuilder<AnnouncementBar> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("AnnouncementBars");
        builder.Property(x => x.MessageFa).HasMaxLength(AnnouncementBar.MessageMaxLength).IsRequired();
        builder.Property(x => x.MessageEn).HasMaxLength(AnnouncementBar.MessageMaxLength).IsRequired();
        builder.Property(x => x.LinkUrl).HasMaxLength(AnnouncementBar.LinkUrlMaxLength).IsRequired();
        builder.Property(x => x.BackgroundImageUrl).HasMaxLength(AnnouncementBar.BackgroundImageUrlMaxLength).IsRequired();
        builder.Property(x => x.BackgroundColor).HasMaxLength(ThemeSetting.ColorMaxLength).IsRequired();
        builder.Property(x => x.TextColor).HasMaxLength(ThemeSetting.ColorMaxLength).IsRequired();
        builder.Property(x => x.HeightPx).IsRequired();
        builder.Property(x => x.DisplayOrder).IsRequired();
        builder.HasIndex(x => new { x.IsActive, x.StartsAt, x.EndsAt });
    }
}

public class ThemeSettingConfiguration : IEntityTypeConfiguration<ThemeSetting>
{
    public void Configure(EntityTypeBuilder<ThemeSetting> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ThemeSettings");
        builder.Property(x => x.Name).HasMaxLength(ThemeSetting.NameMaxLength).IsRequired();
        foreach (var name in new[]
                 {
                     nameof(ThemeSetting.PrimaryColor), nameof(ThemeSetting.SecondaryColor),
                     nameof(ThemeSetting.HighlightColor), nameof(ThemeSetting.NeutralColor),
                     nameof(ThemeSetting.SuccessColor), nameof(ThemeSetting.ErrorColor),
                     nameof(ThemeSetting.WarningColor), nameof(ThemeSetting.InfoColor),
                     nameof(ThemeSetting.SurfaceColor), nameof(ThemeSetting.SurfaceMutedColor),
                     nameof(ThemeSetting.BorderColor), nameof(ThemeSetting.TextColor),
                     nameof(ThemeSetting.TextMutedColor),
                 })
        {
            builder.Property(name).HasMaxLength(ThemeSetting.ColorMaxLength).IsRequired();
        }
        // Defaults keep existing rows looking exactly as before (Vazirmatn, medium sizes).
        builder.Property(x => x.FontFamily).HasMaxLength(ThemeFonts.MaxLength).IsRequired().HasDefaultValue(ThemeFonts.Default);
        builder.Property(x => x.HeadingFontFamily).HasMaxLength(ThemeFonts.MaxLength).IsRequired().HasDefaultValue(ThemeFonts.Default);
        builder.Property(x => x.BodyTextSize).HasMaxLength(ThemeTextSizes.MaxLength).IsRequired().HasDefaultValue(ThemeTextSizes.Medium);
        builder.Property(x => x.HeadingTextSize).HasMaxLength(ThemeTextSizes.MaxLength).IsRequired().HasDefaultValue(ThemeTextSizes.Medium);
        builder.HasIndex(x => x.IsActive);
    }
}

public class CustomFontConfiguration : IEntityTypeConfiguration<CustomFont>
{
    public void Configure(EntityTypeBuilder<CustomFont> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("CustomFonts");
        builder.Ignore(x => x.Key);
        builder.Property(x => x.NameFa).HasMaxLength(CustomFont.MaxNameLength).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(CustomFont.MaxNameLength).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(20).IsRequired();
        builder.Property(x => x.FileUrl).HasMaxLength(CustomFont.FileUrlMaxLength).IsRequired();
        builder.HasIndex(x => x.IsActive);
    }
}

public class FaqConfiguration : IEntityTypeConfiguration<Faq>
{
    public void Configure(EntityTypeBuilder<Faq> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("Faqs");
        builder.Property(x => x.Question).HasMaxLength(Faq.QuestionMaxLength).IsRequired();
        builder.Property(x => x.Answer).HasMaxLength(Faq.AnswerMaxLength).IsRequired();
        builder.Property(x => x.DisplayOrder).IsRequired();
        builder.HasIndex(x => new { x.IsActive, x.DisplayOrder });
    }
}

public class SiteFeedbackConfiguration : IEntityTypeConfiguration<SiteFeedback>
{
    public void Configure(EntityTypeBuilder<SiteFeedback> builder)
    {
        builder.ToTable("SiteFeedback");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Message).HasMaxLength(SiteFeedback.MessageMaxLength).IsRequired();
        builder.Property(x => x.SubmittedOn).IsRequired();
    }
}

public class ContactRequestConfiguration : IEntityTypeConfiguration<ContactRequest>
{
    public void Configure(EntityTypeBuilder<ContactRequest> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("ContactRequests");
        builder.Property(x => x.FirstName).HasMaxLength(ContactRequest.NameMaxLength).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(ContactRequest.NameMaxLength).IsRequired();
        builder.Property(x => x.PhoneNumber).HasMaxLength(ContactRequest.PhoneMaxLength).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(ContactRequest.EmailMaxLength);
        builder.Property(x => x.Address).HasMaxLength(ContactRequest.AddressMaxLength);
        builder.Property(x => x.PreferredContactTime).HasMaxLength(ContactRequest.PreferredContactTimeMaxLength);
        builder.Property(x => x.Message).HasMaxLength(ContactRequest.MessageMaxLength);
        builder.Property(x => x.IsReviewed).IsRequired();
        builder.Property(x => x.AdminNote).HasMaxLength(ContactRequest.AdminNoteMaxLength);
        builder.Ignore(x => x.FullName);
        builder.HasIndex(x => new { x.IsReviewed, x.CreatedAt });
        builder.HasIndex(x => x.PhoneNumber);
    }
}

public class VocabularyWordConfiguration : IEntityTypeConfiguration<VocabularyWord>
{
    public void Configure(EntityTypeBuilder<VocabularyWord> builder)
    {
        BaseEntityConfig.ConfigureBase(builder);
        builder.ToTable("VocabularyWords");
        builder.Property(x => x.LanguageId).HasDefaultValue(ContentLanguage.EnglishId);
        builder.HasOne<ContentLanguage>().WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Word).HasMaxLength(VocabularyWord.WordMaxLength).IsRequired();
        builder.Property(x => x.NormalizedWord).HasMaxLength(VocabularyWord.WordMaxLength).IsRequired();
        builder.Property(x => x.Meaning).HasMaxLength(VocabularyWord.MeaningMaxLength).IsRequired();
        builder.Property(x => x.Ipa).HasMaxLength(VocabularyWord.IpaMaxLength);
        builder.Property(x => x.Example).HasMaxLength(VocabularyWord.ExampleMaxLength);
        builder.Property(x => x.Level).HasMaxLength(10);
        builder.Property(x => x.PartOfSpeech).HasMaxLength(VocabularyWord.PartOfSpeechMaxLength);
        builder.HasIndex(x => new { x.LanguageId, x.NormalizedWord }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Level);
    }
}
