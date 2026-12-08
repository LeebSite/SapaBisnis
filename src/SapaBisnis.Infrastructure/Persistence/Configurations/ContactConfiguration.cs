using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.PhoneNumber).HasMaxLength(30).IsRequired();
        builder.HasIndex(c => c.PhoneNumber).IsUnique();
        builder.Property(c => c.Name).HasMaxLength(200);
        builder.Property(c => c.Source).HasMaxLength(20).IsRequired();
        builder.Property(c => c.OptInBroadcast).IsRequired();
        builder.HasMany(c => c.Labels)
            .WithOne(l => l.Contact)
            .HasForeignKey(l => l.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Deals)
            .WithOne(d => d.Contact)
            .HasForeignKey(d => d.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
