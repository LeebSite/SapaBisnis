using MediatR;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// Hapus kontak (soft delete). Kartu deal dan percakapan milik kontak
/// ikut disembunyikan supaya daftar inbox dan papan kanban tidak
/// menampilkan kartu tanpa nama — datanya tetap tersimpan di database
/// (soft delete) dan tidak terhapus permanen.
/// </summary>
public record DeleteContactCommand(Guid Id) : IRequest<Result>;

public class DeleteContactCommandHandler : IRequestHandler<DeleteContactCommand, Result>
{
    private readonly IAppDbContext _db;
    private readonly IDateTimeService _clock;

    public DeleteContactCommandHandler(IAppDbContext db, IDateTimeService clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result> Handle(DeleteContactCommand request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .Include(c => c.Deals)
            .Include(c => c.Conversations)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (contact is null)
        {
            return Result.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        var now = _clock.UtcNow;
        contact.IsDeleted = true;
        contact.DeletedAt = now;
        foreach (var deal in contact.Deals)
        {
            deal.IsDeleted = true;
            deal.DeletedAt = now;
        }
        foreach (var conversation in contact.Conversations)
        {
            conversation.IsDeleted = true;
            conversation.DeletedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
