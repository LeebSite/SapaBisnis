using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class BroadcastConfiguration : IEntityTypeConfiguration<Broadcast>
{
    public void Configure(EntityTypeBuilder<Broadcast> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Status).IsRequired();
        builder.Property(b => b.TargetLabel).HasMaxLength(100);
        builder.HasOne(b => b.MessageTemplate)
            .WithMany(t => t.Broadcasts)
            .HasForeignKey(b => b.MessageTemplateId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(b => b.Recipients)
            .WithOne(r => r.Broadcast)
            .HasForeignKey(r => r.BroadcastId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(b => b.Status);
        builder.HasIndex(b => b.CreatedAt);
    }
}

public class BroadcastRecipientConfiguration : IEntityTypeConfiguration<BroadcastRecipient>
{
    public void Configure(EntityTypeBuilder<BroadcastRecipient> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.RenderedBody).HasMaxLength(4000).IsRequired();
        builder.Property(r => r.Status).IsRequired();
        builder.Property(r => r.ErrorMessage).HasMaxLength(500);
        builder.HasOne(r => r.Contact)
            .WithMany()
            .HasForeignKey(r => r.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.BroadcastId);
        builder.HasIndex(r => new { r.BroadcastId, r.Status });
        // Satu kontak hanya sekali per broadcast.
        builder.HasIndex(r => new { r.BroadcastId, r.ContactId }).IsUnique();
    }
}
