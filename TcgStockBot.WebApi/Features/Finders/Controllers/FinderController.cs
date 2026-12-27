using System.Net;
using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Mvc;
using TcgStockBot.WebApi.Extensions.Services;
using TcgStockBot.WebApi.Features.Finders.Models.DTOs;
using TcgStockBot.WebApi.Features.Finders.Services;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Finders.Controllers;

/// <summary>
/// The guided search.
/// </summary>
/// <param name="logger">Logger.</param>
/// <param name="finderService">Search rules.</param>
[Authorize]
[Route("finder")]
[ApiController]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ProducesErrorResponseType(typeof(ApiValidationProblemDetails))]
[ProducesResponseType((int)HttpStatusCode.BadRequest)]
[ProducesResponseType((int)HttpStatusCode.Unauthorized)]
internal sealed class FinderController(
    ILogger<FinderController> logger,
    IFinderService finderService) : InternalControllerBase
{
    private readonly ILogger<FinderController> _logger = logger;
    private readonly IFinderService _finderService = finderService;

    /// <summary>
    /// Searches one store of the list by game, set, format and language.
    /// </summary>
    /// <param name="item">The store and what to look for.</param>
    /// <returns>Everything the store returned, each with its verdict.</returns>
    [HttpPost("search")]
    [ProducesResponseType<List<ListingReportDTO>>((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.NotFound)]
    [SwaggerOperation(Summary = "FinderSearch", OperationId = "FinderSearch")]
    public async Task<ActionResult<List<ListingReportDTO>>> FinderSearchAsync(FinderSearchRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("FinderSearch");

        var apiResponse = await _finderService.SearchAsync(item);
        return apiResponse.ToActionResult();
    }

    /// <summary>
    /// Reads a free text as a guided search.
    /// </summary>
    /// <param name="item">The text.</param>
    /// <returns>Its game, set, format and language.</returns>
    [HttpPost("read")]
    [ProducesResponseType<FinderReadDTO>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "FinderRead", OperationId = "FinderRead")]
    public async Task<ActionResult<FinderReadDTO>> FinderReadAsync(FinderReadRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("FinderRead");

        var apiResponse = await _finderService.ReadAsync(item);
        return apiResponse.ToActionResult();
    }
}
