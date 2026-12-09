using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Features.Pipeline;

namespace SapaBisnis.Api.Controllers;

public record CreatePipelineStageRequest(string Name, int? SortOrder);
public record UpdatePipelineStageRequest(string Name);
public record ReorderPipelineStagesRequest(IReadOnlyList<Guid> StageIds);
public record CreateDealRequest(Guid ContactId, Guid PipelineStageId, string Title, decimal Value, string? Notes);
public record UpdateDealRequest(string Title, decimal Value, string? Notes);
public record MoveDealRequest(Guid ToPipelineStageId, int? Position);

/// <summary>
/// Pipeline kanban (Blueprint Bab 2 &amp; 7, Tahap 3): papan kanban,
/// tahap CRUD + reorder, dan kartu deal CRUD + pindah tahap + riwayat.
/// Semua endpoint butuh JWT + permission pipeline.* (role User/Agent
/// mendapat keduanya dari seed). Setiap perubahan disiarkan lewat
/// SignalR (hub /hubs/inbox) supaya papan kanban di semua agent yang
/// online ikut berubah tanpa refresh.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PipelineController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public PipelineController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Papan kanban lengkap: kolom per tahap + kartu deal di dalamnya.</summary>
    [HttpGet("board")]
    [Authorize(Policy = "pipeline.read")]
    public async Task<IActionResult> GetBoard(CancellationToken ct)
    {
        var result = await _sender.Send(new GetPipelineBoardQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Detail kartu deal + riwayat pindah tahapnya.</summary>
    [HttpGet("deals/{id:guid}")]
    [Authorize(Policy = "pipeline.read")]
    public async Task<IActionResult> GetDeal(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetDealQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Buat tahap pipeline baru (label tahap bisa diganti nanti).</summary>
    [HttpPost("stages")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> CreateStage([FromBody] CreatePipelineStageRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreatePipelineStageCommand(request.Name, request.SortOrder), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("PipelineStageChanged", result.Value, ct);
        return CreatedAtAction(nameof(GetBoard), result.Value);
    }

    /// <summary>Ubah nama tahap (label tahap bisa diganti).</summary>
    [HttpPut("stages/{id:guid}")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> UpdateStage(Guid id, [FromBody] UpdatePipelineStageRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdatePipelineStageCommand(id, request.Name), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("PipelineStageChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus tahap. Ditolak bila tahap masih berisi kartu.</summary>
    [HttpDelete("stages/{id:guid}")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> DeleteStage(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeletePipelineStageCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("PipelineStageChanged", new { stageId = id, deleted = true }, ct);
        return NoContent();
    }

    /// <summary>Susun ulang urutan kolom kanban. Daftar harus berisi tepat semua tahap.</summary>
    [HttpPost("stages/reorder")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> ReorderStages([FromBody] ReorderPipelineStagesRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new ReorderPipelineStagesCommand(request.StageIds), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("PipelineStageChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Buat kartu deal baru untuk satu kontak di satu tahap.</summary>
    [HttpPost("deals")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> CreateDeal([FromBody] CreateDealRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateDealCommand(
            request.ContactId, request.PipelineStageId, request.Title,
            request.Value, request.Notes), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("DealCreated", result.Value, ct);
        return CreatedAtAction(nameof(GetDeal), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Ubah judul, nilai, atau catatan kartu deal.</summary>
    [HttpPut("deals/{id:guid}")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> UpdateDeal(Guid id, [FromBody] UpdateDealRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdateDealCommand(id, request.Title, request.Value, request.Notes), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("DealUpdated", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus kartu deal.</summary>
    [HttpDelete("deals/{id:guid}")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> DeleteDeal(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteDealCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("DealUpdated", new { dealId = id, deleted = true }, ct);
        return NoContent();
    }

    /// <summary>Pindah kartu deal ke tahap lain (atau susun ulang di tahap yang sama). Riwayat pindah tercatat.</summary>
    [HttpPost("deals/{id:guid}/move")]
    [Authorize(Policy = "pipeline.manage")]
    public async Task<IActionResult> MoveDeal(Guid id, [FromBody] MoveDealRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new MoveDealCommand(id, request.ToPipelineStageId, request.Position), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("DealMoved", result.Value, ct);
        return Ok(result.Value);
    }
}
