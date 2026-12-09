using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public sealed class ContentLanguageConfiguration : IEntityTypeConfiguration<ContentLanguage>
{
    public void Configure(EntityTypeBuilder<ContentLanguage> builder)
    {
        builder.ToTable("ContentLanguages");
        // Keep generated IDs clear of the reserved English row.
        builder.Property(x => x.Id).UseIdentityByDefaultColumn().HasIdentityOptions(startValue: 2);
        builder.Property(x => x.Name).HasMaxLength(ContentLanguage.NameMaxLength).IsRequired();
        builder.Property(x => x.NormalizedName).HasMaxLength(ContentLanguage.NameMaxLength).IsRequired();
        builder.HasIndex(x => x.NormalizedName).IsUnique();
        builder.HasData(new { Id = ContentLanguage.EnglishId, Name = "English", NormalizedName = "ENGLISH" });
    }
}
