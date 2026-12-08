using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class PipelineStageConfiguration : IEntityTypeConfiguration<PipelineStage>
{
    public void Configure(EntityTypeBuilder<PipelineStage> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(50).IsRequired();
        builder.Property(s => s.SortOrder).IsRequired();
        builder.HasIndex(s => s.SortOrder);
        builder.HasMany(s => s.Deals)
            .WithOne(d => d.PipelineStage)
            .HasForeignKey(d => d.PipelineStageId)
            // Tahap yang masih berisi kartu tidak boleh dihapus paksa di
            // database — handler menolaknya dulu dengan 409 (lihat
            // DeletePipelineStageCommand). Restrict menjaga kartu tidak
            // ikut terhapus diam-diam.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
