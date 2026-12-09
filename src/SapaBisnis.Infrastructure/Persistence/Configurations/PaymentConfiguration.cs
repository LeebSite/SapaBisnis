using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.MidtransOrderId).HasMaxLength(50).IsRequired();
        builder.Property(p => p.TransactionId).HasMaxLength(100);
        builder.Property(p => p.PaymentType).HasMaxLength(20).IsRequired();
        builder.Property(p => p.Status).HasMaxLength(30).IsRequired();
        builder.Property(p => p.GrossAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.QrCodeUrl).HasMaxLength(500);
        builder.HasOne(p => p.Order)
            .WithMany()
            .HasForeignKey(p => p.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Booking)
            .WithMany()
            .HasForeignKey(p => p.BookingId)
            .OnDelete(DeleteBehavior.SetNull);
        // Nomor order Midtrans unik — webhook dicocokkan lewat kolom ini.
        builder.HasIndex(p => p.MidtransOrderId).IsUnique();
        builder.HasIndex(p => p.OrderId);
        builder.HasIndex(p => p.Status);
    }
}
