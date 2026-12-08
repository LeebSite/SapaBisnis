using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class ContactLabelConfiguration : IEntityTypeConfiguration<ContactLabel>
{
    public void Configure(EntityTypeBuilder<ContactLabel> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Label).HasMaxLength(50).IsRequired();
        builder.HasOne(l => l.Contact)
            .WithMany(c => c.Labels)
            .HasForeignKey(l => l.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => l.ContactId);
        // Label yang sama (persis) tidak boleh ganda dalam satu kontak.
        // Perbandingan case-insensitive dijaga di handler, bukan di database.
        builder.HasIndex(l => new { l.ContactId, l.Label }).IsUnique();
    }
}
