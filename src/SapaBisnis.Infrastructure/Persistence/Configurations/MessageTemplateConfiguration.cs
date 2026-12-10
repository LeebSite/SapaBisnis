using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class MessageTemplateConfiguration : IEntityTypeConfiguration<MessageTemplate>
{
    public void Configure(EntityTypeBuilder<MessageTemplate> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
        builder.Property(t => t.Category).HasMaxLength(30).IsRequired();
        builder.Property(t => t.Body).HasMaxLength(4000).IsRequired();
        builder.Property(t => t.Language).HasMaxLength(10).IsRequired();
        builder.Property(t => t.MetaTemplateName).HasMaxLength(100);
        builder.Property(t => t.IsActive).IsRequired();
        builder.HasMany(t => t.Broadcasts)
            .WithOne(b => b.MessageTemplate)
            .HasForeignKey(b => b.MessageTemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
