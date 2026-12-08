using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class ConversationLabelConfiguration : IEntityTypeConfiguration<ConversationLabel>
{
    public void Configure(EntityTypeBuilder<ConversationLabel> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Label).HasMaxLength(50).IsRequired();
        builder.HasOne(l => l.Conversation)
            .WithMany(c => c.Labels)
            .HasForeignKey(l => l.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => l.ConversationId);
        // Label yang sama (persis) tidak boleh ganda dalam satu percakapan.
        // Perbandingan case-insensitive dijaga di handler, bukan di database.
        builder.HasIndex(l => new { l.ConversationId, l.Label }).IsUnique();
    }
}
