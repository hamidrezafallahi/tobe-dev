using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LanguageInstitute.Infrastructure.Persistence.Configurations;

public sealed class IndexNowOutboxConfiguration : IEntityTypeConfiguration<IndexNowOutboxMessage>
{
    public void Configure(EntityTypeBuilder<IndexNowOutboxMessage> builder)
    {
        builder.ToTable("IndexNowOutbox");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PathsJson).IsRequired();
        builder.Property(x => x.ErrorCode).HasMaxLength(80);
        builder.HasIndex(x => new { x.CompletedAtUtc, x.AvailableAtUtc });
        builder.HasIndex(x => new { x.CreatedAtUtc, x.Id });
    }
}
