using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class FaqDocumentConfiguration : IEntityTypeConfiguration<FaqDocument>
{
    public void Configure(EntityTypeBuilder<FaqDocument> builder)
    {
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Question).HasMaxLength(500).IsRequired();
        builder.Property(f => f.Answer).HasMaxLength(4000).IsRequired();
        builder.Property(f => f.Keywords).HasMaxLength(500);
        builder.Property(f => f.IsActive).IsRequired();
        builder.HasIndex(f => f.IsActive);
    }
}
