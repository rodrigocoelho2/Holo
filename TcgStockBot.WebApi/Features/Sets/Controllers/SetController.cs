using System.Net;
using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Mvc;
using TcgStockBot.WebApi.Extensions.Services;
using TcgStockBot.WebApi.Features.Monitors.Services;
using TcgStockBot.WebApi.Features.Sets.Models.DTOs;
using TcgStockBot.WebApi.Features.Sets.Services;

namespace TcgStockBot.WebApi.Features.Sets.Controllers;

/// <summary>
/// The sets of every game, with the ones the app learned.
/// </summary>
/// <param name="logger">Logger.</param>
/// <param name="setService">Set rules.</param>
/// <param name="verdictRefresher">Judges the last results again.</param>
[Authorize]
[Route("set")]
[ApiController]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ProducesErrorResponseType(typeof(ApiValidationProblemDetails))]
[ProducesResponseType((int)HttpStatusCode.BadRequest)]
[ProducesResponseType((int)HttpStatusCode.Unauthorized)]
internal sealed class SetController(
    ILogger<SetController> logger,
    ISetService setService,
    IVerdictRefresher verdictRefresher) : InternalControllerBase
{
    private readonly ILogger<SetController> _logger = logger;
    private readonly ISetService _setService = setService;
    private readonly IVerdictRefresher _verdictRefresher = verdictRefresher;

    /// <summary>
    /// Lists every set.
    /// </summary>
    /// <returns>The sets.</returns>
    [HttpGet("list")]
    [ProducesResponseType<List<SetDTO>>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "SetList", OperationId = "SetList")]
    public async Task<ActionResult<List<SetDTO>>> SetListAsync()
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("SetList");

        var apiResponse = await _setService.CatalogAsync();
        return apiResponse.ToActionResult();
    }

    /// <summary>
    /// Says that a learned set is not one, or takes that back.
    /// </summary>
    /// <param name="item">The set and the answer.</param>
    /// <returns>Nothing.</returns>
    [HttpPost("reject")]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.NotFound)]
    [SwaggerOperation(Summary = "SetReject", OperationId = "SetReject")]
    public async Task<ActionResult<string>> SetRejectAsync(SetRejectRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("SetReject");

        var apiResponse = await _setService.RejectAsync(item);
        await _verdictRefresher.RefreshAsync();
        return apiResponse.ToActionResult();
    }
}
