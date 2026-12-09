using Microsoft.EntityFrameworkCore;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Product> Products { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<ContactLabel> ContactLabels { get; }
    DbSet<Conversation> Conversations { get; }
    DbSet<Message> Messages { get; }
    DbSet<ConversationLabel> ConversationLabels { get; }
    DbSet<ConversationNote> ConversationNotes { get; }
    DbSet<PipelineStage> PipelineStages { get; }
    DbSet<Deal> Deals { get; }
    DbSet<DealStageHistory> DealStageHistories { get; }
    DbSet<CatalogItem> CatalogItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
