using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class DealStageHistoryConfiguration : IEntityTypeConfiguration<DealStageHistory>
{
    public void Configure(EntityTypeBuilder<DealStageHistory> builder)
    {
        builder.HasKey(h => h.Id);
        builder.Property(h => h.FromStageName).HasMaxLength(50);
        builder.Property(h => h.ToStageName).HasMaxLength(50).IsRequired();
        builder.Property(h => h.CreatedAt).IsRequired();
        builder.HasOne(h => h.Deal)
            .WithMany(d => d.History)
            .HasForeignKey(h => h.DealId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(h => h.DealId);
        builder.HasIndex(h => h.CreatedAt);
        builder.HasIndex(h => h.MovedByUserId);
    }
}
