using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Dashboard;

namespace SapaBisnis.Api.Controllers;

/// <summary>
/// Dashboard ringkasan (Blueprint Bab 7, Tahap 7): angka hari ini dalam
/// batas hari WIB + percakapan dan order terbaru. Endpoint butuh JWT +
/// permission `dashboard.read` (role User/Agent mendapatnya dari seed).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly ISender _sender;

    public DashboardController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>Ringkasan dashboard hari ini.</summary>
    [HttpGet("summary")]
    [Authorize(Policy = "dashboard.read")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var result = await _sender.Send(new GetDashboardSummaryQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }
}
