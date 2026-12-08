using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Products;

namespace SapaBisnis.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProductsController : ControllerBase
{
    private readonly ISender _sender;

    public ProductsController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [Authorize(Policy = "products.read")]
    public async Task<IActionResult> List([FromQuery] PaginationParams p, CancellationToken ct)
    {
        var result = await _sender.Send(new ListProductsQuery(p), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "products.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetProductByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    [HttpPost]
    [Authorize(Policy = "products.create")]
    public async Task<IActionResult> Create([FromBody] CreateProductCommand command, CancellationToken ct)
    {
        var result = await _sender.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "products.update")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateProductCommand command, CancellationToken ct)
    {
        if (id != command.Id)
        {
            return BadRequest(new { code = "validation", message = "Id di URL dan body tidak sama." });
        }

        var result = await _sender.Send(command, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "products.delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteProductCommand(id), ct);
        return result.IsSuccess
            ? NoContent()
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }
}
