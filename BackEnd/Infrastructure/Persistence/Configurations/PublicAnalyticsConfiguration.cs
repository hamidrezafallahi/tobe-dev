using LanguageInstitute.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public sealed class PublicAnalyticsConfiguration : IEntityTypeConfiguration<PublicAnalyticsCounter>
{
    public void Configure(EntityTypeBuilder<PublicAnalyticsCounter> b)
    {
        b.HasKey(x => new { x.Day, x.PageKind, x.Event });
        b.Property(x => x.PageKind).HasMaxLength(30);
        b.Property(x => x.Event).HasMaxLength(40);
    }
}
