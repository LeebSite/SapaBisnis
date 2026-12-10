using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Status).IsRequired();
        // Mode AI (Tahap 6): true = AI boleh membalas otomatis.
        builder.Property(c => c.AiEnabled).IsRequired();
        builder.HasOne(c => c.Contact)
            .WithMany(c => c.Conversations)
            .HasForeignKey(c => c.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.ContactId);
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.AssignedAgentId);
        builder.HasMany(c => c.Labels)
            .WithOne(l => l.Conversation)
            .HasForeignKey(l => l.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Notes)
            .WithOne(n => n.Conversation)
            .HasForeignKey(n => n.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
