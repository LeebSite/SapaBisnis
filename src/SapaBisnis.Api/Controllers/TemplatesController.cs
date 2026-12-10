using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Templates;

namespace SapaBisnis.Api.Controllers;

public record CreateMessageTemplateRequest(
    string Name,
    string Category,
    string Body,
    string Language,
    string? MetaTemplateName,
    bool IsActive = true);

public record UpdateMessageTemplateRequest(
    string Name,
    string Category,
    string Body,
    string Language,
    string? MetaTemplateName,
    bool IsActive);

/// <summary>
/// Template pesan (Blueprint Bab 7, Tahap 6): daftar template (cari,
/// filter aktif/kategori), detail, buat, ubah, dan hapus. Semua endpoint
/// butuh JWT + permission templates.* (membuat/mengubah/menghapus hanya
/// Admin; Agent boleh membaca). Perubahan template disiarkan lewat SignalR
/// (hub /hubs/inbox) supaya halaman template di semua agent yang online
/// ikut berubah.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TemplatesController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public TemplatesController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar template pesan. Cari lewat ?search=, hanya aktif lewat ?activeOnly=true, filter ?category=marketing|utility.</summary>
    [HttpGet]
    [Authorize(Policy = "templates.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] bool? activeOnly,
        [FromQuery] string? category,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListMessageTemplatesQuery(p, activeOnly, category), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail satu template pesan.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "templates.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetMessageTemplateQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Tambah template pesan baru. Placeholder yang didukung: {{nama}} dan {{nomor}}.</summary>
    [HttpPost]
    [Authorize(Policy = "templates.manage")]
    public async Task<IActionResult> Create([FromBody] CreateMessageTemplateRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateMessageTemplateCommand(
            request.Name, request.Category, request.Body,
            request.Language, request.MetaTemplateName, request.IsActive), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("MessageTemplateChanged", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Ubah template pesan.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "templates.manage")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateMessageTemplateRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdateMessageTemplateCommand(
            id, request.Name, request.Category, request.Body,
            request.Language, request.MetaTemplateName, request.IsActive), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("MessageTemplateChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus template pesan (soft delete).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "templates.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteMessageTemplateCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("MessageTemplateChanged", new { messageTemplateId = id, deleted = true }, ct);
        return NoContent();
    }
}
