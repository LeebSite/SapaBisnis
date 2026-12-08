using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Inbox;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Application.Features.Contacts;

/// <summary>
/// Detail kontak + riwayat chat per kontak: semua percakapan beserta
/// pesan-pesannya (dari data Tahap 1–2) dan kartu deal milik kontak.
/// Berbeda dengan detail percakapan di inbox yang hanya menampilkan
/// satu percakapan, di sini seluruh riwayat chat satu orang terlihat.
/// </summary>
public record GetContactQuery(Guid ContactId) : IRequest<Result<ContactDetailDto>>;

public class GetContactQueryHandler : IRequestHandler<GetContactQuery, Result<ContactDetailDto>>
{
    private readonly IAppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public GetContactQueryHandler(IAppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<Result<ContactDetailDto>> Handle(
        GetContactQuery request, CancellationToken cancellationToken)
    {
        var contact = await _db.Contacts
            .Include(c => c.Labels)
            .Include(c => c.Conversations).ThenInclude(conv => conv.Messages)
            .Include(c => c.Deals).ThenInclude(d => d.PipelineStage)
            .FirstOrDefaultAsync(c => c.Id == request.ContactId, cancellationToken);

        if (contact is null)
        {
            return Result<ContactDetailDto>.Failure(Error.NotFound("Kontak tidak ditemukan."));
        }

        var agentNames = await InboxMapper.LoadAgentNamesAsync(
            _users, contact.Conversations.Select(c => c.AssignedAgentId), cancellationToken);

        return Result<ContactDetailDto>.Success(ContactMapper.ToDetailDto(contact, agentNames));
    }
}
