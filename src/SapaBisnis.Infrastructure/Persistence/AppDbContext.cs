using System.Data;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Domain.Common;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<AppUser, AppRole, Guid>, IAppDbContext
{
    private readonly ICurrentUserService? _currentUser;
    private readonly IDateTimeService? _clock;

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService currentUser,
        IDateTimeService clock)
        : base(options)
    {
        _currentUser = currentUser;
        _clock = clock;
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<ContactLabel> ContactLabels => Set<ContactLabel>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ConversationLabel> ConversationLabels => Set<ConversationLabel>();
    public DbSet<ConversationNote> ConversationNotes => Set<ConversationNote>();
    public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealStageHistory> DealStageHistories => Set<DealStageHistory>();
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<Broadcast> Broadcasts => Set<Broadcast>();
    public DbSet<BroadcastRecipient> BroadcastRecipients => Set<BroadcastRecipient>();
    public DbSet<FaqDocument> FaqDocuments => Set<FaqDocument>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    /// <summary>
    /// Transaksi eksplisit (dipakai anti double booking Tahap 4):
    /// cek konflik slot dan simpan booking dalam satu transaksi
    /// Serializable supaya dua booking bersamaan di slot yang sama
    /// tidak bisa sama-sama berhasil.
    /// </summary>
    public Task<IDbContextTransaction> BeginTransactionAsync(
        IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        // Transaksi eksplisit hanya didukung provider relasional.
        // Di provider InMemory (test integrasi) BeginTransactionAsync
        // melempar InvalidOperationException, jadi kembalikan transaksi
        // no-op: cek konflik dan simpan tetap berjalan, hanya tanpa
        // jaminan isolasi. Cek nama provider agar Infrastructure tidak
        // perlu mereferensikan paket InMemory (pola sama seperti SeedData).
        // Perilaku PostgreSQL tidak berubah.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
            return Task.FromResult<IDbContextTransaction>(new NoOpDbContextTransaction());

        return Database.BeginTransactionAsync(isolationLevel, cancellationToken);
    }

    /// <summary>Transaksi dummy untuk provider non-relasional.</summary>
    private sealed class NoOpDbContextTransaction : IDbContextTransaction
    {
        public Guid TransactionId { get; } = Guid.NewGuid();

        public void Commit()
        {
        }

        public Task CommitAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Rollback()
        {
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Soft delete: semua entity audit otomatis disembunyikan saat IsDeleted.
        builder.Entity<Product>().HasQueryFilter(p => !p.IsDeleted);
        builder.Entity<Contact>().HasQueryFilter(c => !c.IsDeleted);
        builder.Entity<ContactLabel>().HasQueryFilter(l => !l.IsDeleted);
        builder.Entity<Conversation>().HasQueryFilter(c => !c.IsDeleted);
        builder.Entity<ConversationLabel>().HasQueryFilter(l => !l.IsDeleted);
        builder.Entity<ConversationNote>().HasQueryFilter(n => !n.IsDeleted);
        builder.Entity<PipelineStage>().HasQueryFilter(s => !s.IsDeleted);
        builder.Entity<Deal>().HasQueryFilter(d => !d.IsDeleted);
        // Template, broadcast & FAQ (Tahap 6).
        builder.Entity<MessageTemplate>().HasQueryFilter(t => !t.IsDeleted);
        builder.Entity<Broadcast>().HasQueryFilter(b => !b.IsDeleted);
        builder.Entity<BroadcastRecipient>().HasQueryFilter(r => !r.IsDeleted);
        builder.Entity<FaqDocument>().HasQueryFilter(f => !f.IsDeleted);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock?.UtcNow ?? DateTimeOffset.UtcNow;
        var user = _currentUser?.UserName ?? _currentUser?.Email ?? "system";

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = user;
            }

            if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = user;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
