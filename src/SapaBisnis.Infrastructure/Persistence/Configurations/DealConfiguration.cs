using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class DealConfiguration : IEntityTypeConfiguration<Deal>
{
    public void Configure(EntityTypeBuilder<Deal> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Title).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Value).HasPrecision(18, 2).IsRequired();
        builder.Property(d => d.Notes).HasMaxLength(2000);
        builder.Property(d => d.Position).IsRequired();
        builder.HasOne(d => d.Contact)
            .WithMany(c => c.Deals)
            .HasForeignKey(d => d.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => d.ContactId);
        builder.HasIndex(d => d.PipelineStageId);
        builder.HasIndex(d => new { d.PipelineStageId, d.Position });
        builder.HasMany(d => d.History)
            .WithOne(h => h.Deal)
            .HasForeignKey(h => h.DealId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
