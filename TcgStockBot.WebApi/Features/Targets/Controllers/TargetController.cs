using System.Net;
using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Mvc;
using TcgStockBot.WebApi.Extensions.Services;
using TcgStockBot.WebApi.Features.Targets.Models.DTOs;
using TcgStockBot.WebApi.Features.Targets.Services;

namespace TcgStockBot.WebApi.Features.Targets.Controllers;

/// <summary>
/// "Tell me at €X", per product.
/// </summary>
/// <param name="logger">Logger.</param>
/// <param name="targetService">Target rules.</param>
[Authorize]
[Route("target")]
[ApiController]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ProducesErrorResponseType(typeof(ApiValidationProblemDetails))]
[ProducesResponseType((int)HttpStatusCode.BadRequest)]
[ProducesResponseType((int)HttpStatusCode.Unauthorized)]
internal sealed class TargetController(
    ILogger<TargetController> logger,
    ITargetService targetService) : InternalControllerBase
{
    private readonly ILogger<TargetController> _logger = logger;
    private readonly ITargetService _targetService = targetService;

    /// <summary>
    /// Lists the prices to wait for.
    /// </summary>
    /// <returns>The targets.</returns>
    [HttpGet("list")]
    [ProducesResponseType<List<PriceTargetDTO>>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "TargetList", OperationId = "TargetList")]
    public async Task<ActionResult<List<PriceTargetDTO>>> TargetListAsync()
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("TargetList");

        var apiResponse = await _targetService.ListAsync();
        return apiResponse.ToActionResult();
    }

    /// <summary>
    /// Sets the price of a product, or removes it.
    /// </summary>
    /// <param name="item">The product and the price.</param>
    /// <returns>Nothing.</returns>
    [HttpPost("save")]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "TargetSave", OperationId = "TargetSave")]
    public async Task<ActionResult<string>> TargetSaveAsync(PriceTargetSaveRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("TargetSave");

        var apiResponse = await _targetService.SaveAsync(item);
        return apiResponse.ToActionResult();
    }
}
