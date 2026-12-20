using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public sealed class SeoSettingConfiguration : IEntityTypeConfiguration<SeoSetting>
{
    public void Configure(EntityTypeBuilder<SeoSetting> b)
    {
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.RoutePath, x.MatchPrefix }).IsUnique();
        b.Property(x => x.RoutePath).HasMaxLength(500);
        b.Property(x => x.CanonicalPath).HasMaxLength(500);
        b.Property(x => x.TitleFa).HasMaxLength(200);
        b.Property(x => x.TitleEn).HasMaxLength(200);
        b.Property(x => x.DescriptionFa).HasMaxLength(500);
        b.Property(x => x.DescriptionEn).HasMaxLength(500);
        b.Property(x => x.OgImageUrl).HasMaxLength(500);
    }
}
