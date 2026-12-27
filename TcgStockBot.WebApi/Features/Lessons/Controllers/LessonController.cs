using System.Net;
using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Mvc;
using TcgStockBot.WebApi.Extensions.Services;
using TcgStockBot.WebApi.Features.Lessons.Models.DTOs;
using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Monitors.Services;

namespace TcgStockBot.WebApi.Features.Lessons.Controllers;

/// <summary>
/// What the owner taught about the search results.
/// </summary>
/// <param name="logger">Logger.</param>
/// <param name="lessonService">Lesson rules.</param>
/// <param name="verdictRefresher">Judges the last results again.</param>
[Authorize]
[Route("lesson")]
[ApiController]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ProducesErrorResponseType(typeof(ApiValidationProblemDetails))]
[ProducesResponseType((int)HttpStatusCode.BadRequest)]
[ProducesResponseType((int)HttpStatusCode.Unauthorized)]
internal sealed class LessonController(
    ILogger<LessonController> logger,
    ILessonService lessonService,
    IVerdictRefresher verdictRefresher) : InternalControllerBase
{
    private readonly ILogger<LessonController> _logger = logger;
    private readonly ILessonService _lessonService = lessonService;
    private readonly IVerdictRefresher _verdictRefresher = verdictRefresher;

    /// <summary>
    /// Lists what was taught.
    /// </summary>
    /// <returns>The lessons, newest first.</returns>
    [HttpGet("list")]
    [ProducesResponseType<List<LessonDTO>>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "LessonList", OperationId = "LessonList")]
    public async Task<ActionResult<List<LessonDTO>>> LessonListAsync()
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("LessonList");

        var apiResponse = await _lessonService.ListAsync();
        return apiResponse.ToActionResult();
    }

    /// <summary>
    /// Teaches a lesson.
    /// </summary>
    /// <param name="item">The listing and the answer.</param>
    /// <returns>The lesson.</returns>
    [HttpPost("save")]
    [ProducesResponseType<LessonDTO>((int)HttpStatusCode.OK)]
    [SwaggerOperation(Summary = "LessonSave", OperationId = "LessonSave")]
    public async Task<ActionResult<LessonDTO>> LessonSaveAsync(LessonSaveRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("LessonSave");

        var apiResponse = await _lessonService.SaveAsync(item);
        await _verdictRefresher.RefreshAsync();
        return apiResponse.ToActionResult();
    }

    /// <summary>
    /// Undoes a lesson, or brings it back.
    /// </summary>
    /// <param name="item">The lesson.</param>
    /// <returns>Nothing.</returns>
    [HttpPost("undo")]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.NotFound)]
    [SwaggerOperation(Summary = "LessonUndo", OperationId = "LessonUndo")]
    public async Task<ActionResult<string>> LessonUndoAsync(LessonUndoRequest item)
    {
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("LessonUndo");

        var apiResponse = await _lessonService.UndoAsync(item);
        await _verdictRefresher.RefreshAsync();
        return apiResponse.ToActionResult();
    }
}
