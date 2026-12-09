using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Resource).HasMaxLength(200).IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(2000);
        builder.Property(b => b.Status).IsRequired();
        builder.HasOne(b => b.Contact)
            .WithMany()
            .HasForeignKey(b => b.ContactId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.CatalogItem)
            .WithMany()
            .HasForeignKey(b => b.CatalogItemId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(b => b.Order)
            .WithMany()
            .HasForeignKey(b => b.OrderId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(b => b.Resource);
        builder.HasIndex(b => new { b.Resource, b.StartAt, b.EndAt });
        // Catatan anti double booking: tidak ada unique constraint
        // database per jam — konflik slot dicek di handler
        // (CreateBookingCommand) di dalam transaksi database.
    }
}
