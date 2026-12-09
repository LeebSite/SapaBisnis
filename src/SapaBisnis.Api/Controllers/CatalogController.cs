using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Catalog;

namespace SapaBisnis.Api.Controllers;

public record CreateCatalogItemRequest(
    string Name,
    string? Description,
    string? Category,
    decimal Price,
    bool IsAvailable = true);

public record UpdateCatalogItemRequest(
    string Name,
    string? Description,
    string? Category,
    decimal Price,
    bool IsAvailable);

/// <summary>
/// Katalog (Blueprint Bab 7, Tahap 4): daftar item (cari, filter
/// tersedia/kategori), detail, buat, ubah, dan hapus. Semua endpoint
/// butuh JWT + permission catalog.* (role User/Agent mendapat
/// keduanya dari seed). Perubahan katalog disiarkan lewat SignalR
/// (hub /hubs/inbox) supaya halaman katalog di semua agent yang online
/// ikut berubah.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CatalogController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public CatalogController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar item katalog. Cari lewat ?search=, hanya tersedia lewat ?availableOnly=true, filter ?category=.</summary>
    [HttpGet]
    [Authorize(Policy = "catalog.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] bool? availableOnly,
        [FromQuery] string? category,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListCatalogItemsQuery(p, availableOnly, category), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail satu item katalog.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "catalog.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetCatalogItemQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Tambah item katalog baru.</summary>
    [HttpPost]
    [Authorize(Policy = "catalog.manage")]
    public async Task<IActionResult> Create([FromBody] CreateCatalogItemRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateCatalogItemCommand(
            request.Name, request.Description, request.Category,
            request.Price, request.IsAvailable), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("CatalogItemChanged", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Ubah item katalog, termasuk status tersedia/habis.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "catalog.manage")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCatalogItemRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdateCatalogItemCommand(
            id, request.Name, request.Description, request.Category,
            request.Price, request.IsAvailable), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("CatalogItemChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus item katalog (soft delete).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "catalog.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteCatalogItemCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("CatalogItemChanged", new { catalogItemId = id, deleted = true }, ct);
        return NoContent();
    }
}
