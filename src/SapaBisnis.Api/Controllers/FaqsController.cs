using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Faqs;

namespace SapaBisnis.Api.Controllers;

public record CreateFaqDocumentRequest(
    string Question,
    string Answer,
    string? Keywords,
    bool IsActive = true);

public record UpdateFaqDocumentRequest(
    string Question,
    string Answer,
    string? Keywords,
    bool IsActive);

/// <summary>
/// Dokumen FAQ toko (Blueprint Bab 7, Tahap 6): daftar FAQ (cari, filter
/// aktif), detail, buat, ubah, dan hapus. Semua endpoint butuh JWT +
/// permission faq.* (membuat/mengubah/menghapus hanya Admin; Agent boleh
/// membaca). FAQ aktif adalah sumber jawaban AI agent — ubah jawaban di
/// sini, AI langsung memakai jawaban baru.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FaqsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public FaqsController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar dokumen FAQ. Cari lewat ?search=, hanya aktif lewat ?activeOnly=true.</summary>
    [HttpGet]
    [Authorize(Policy = "faq.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] bool? activeOnly,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListFaqDocumentsQuery(p, activeOnly), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail satu dokumen FAQ.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "faq.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetFaqDocumentQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Tambah dokumen FAQ baru.</summary>
    [HttpPost]
    [Authorize(Policy = "faq.manage")]
    public async Task<IActionResult> Create([FromBody] CreateFaqDocumentRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateFaqDocumentCommand(
            request.Question, request.Answer, request.Keywords, request.IsActive), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("FaqDocumentChanged", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Ubah dokumen FAQ.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "faq.manage")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateFaqDocumentRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdateFaqDocumentCommand(
            id, request.Question, request.Answer, request.Keywords, request.IsActive), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("FaqDocumentChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus dokumen FAQ (soft delete).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "faq.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteFaqDocumentCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("FaqDocumentChanged", new { faqDocumentId = id, deleted = true }, ct);
        return NoContent();
    }
}
