using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class ConversationNoteConfiguration : IEntityTypeConfiguration<ConversationNote>
{
    public void Configure(EntityTypeBuilder<ConversationNote> builder)
    {
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Body).IsRequired();
        builder.HasOne(n => n.Conversation)
            .WithMany(c => c.Notes)
            .HasForeignKey(n => n.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => n.ConversationId);
        builder.HasIndex(n => n.CreatedAt);
    }
}
