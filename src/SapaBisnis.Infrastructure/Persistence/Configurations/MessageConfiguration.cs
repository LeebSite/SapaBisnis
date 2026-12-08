using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Type).HasMaxLength(30).IsRequired();
        builder.Property(m => m.Body).IsRequired();
        builder.Property(m => m.Provider).HasMaxLength(20).IsRequired();
        builder.Property(m => m.ExternalId).HasMaxLength(100);
        builder.Property(m => m.SentAt).IsRequired();
        builder.Property(m => m.CreatedAt).IsRequired();
        // Id agent pengirim balasan (Tahap 2). Null untuk pesan masuk pelanggan.
        builder.HasIndex(m => m.SentByUserId);
        builder.HasOne(m => m.Conversation)
            .WithMany(c => c.Messages)
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => m.ConversationId);
        builder.HasIndex(m => m.SentAt);
        // Dedupe pesan masuk: satu ID provider tidak boleh tersimpan dua kali.
        builder.HasIndex(m => new { m.Provider, m.ExternalId }).IsUnique();
    }
}
