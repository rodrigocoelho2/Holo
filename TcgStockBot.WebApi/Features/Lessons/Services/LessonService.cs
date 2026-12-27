using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Services;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Lessons.Models.DTOs;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;
using TcgStockBot.WebApi.Features.Lessons.Repositories;

namespace TcgStockBot.WebApi.Features.Lessons.Services;

/// <summary>
/// Default <see cref="ILessonService"/>.
/// </summary>
/// <param name="lessonRepository">The lessons.</param>
/// <param name="globalizationHelper">Translations.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class LessonService(
    ILessonRepository lessonRepository,
    IGlobalizationHelper globalizationHelper,
    TimeProvider timeProvider) : ILessonService
{
    private const string FieldTitle = "Title";
    private const string FieldUrl = "Url";
    private const string FieldWords = "Words";
    private const string FieldAnswer = "Answer";

    private readonly ILessonRepository _lessonRepository = lessonRepository;
    private readonly IGlobalizationHelper _globalizationHelper = globalizationHelper;
    private readonly TimeProvider _timeProvider = timeProvider;

    /// <inheritdoc />
    public async Task<ServiceApiResponse<List<LessonDTO>>> ListAsync()
    {
        var lessons = await _lessonRepository.ListAsync();
        return ServiceApiResponse<List<LessonDTO>>.Success(
            [.. lessons.OrderByDescending(static lesson => lesson.At).Select(static lesson => new LessonDTO(lesson))]);
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<LessonDTO>> SaveAsync(LessonSaveRequest item)
    {
        var validationErrors = await ValidateAsync(item);
        if (validationErrors.Count > 0)
        {
            return ServiceApiResponse<LessonDTO>
                .ValidationProblems(await _globalizationHelper.TranslateAsync(nameof(TranslationKeys.ValidationProblems)))
                .AddErrorRange(validationErrors);
        }

        var now = _timeProvider.GetUtcNow();
        var lesson = new Lesson
        {
            Id = Guid.NewGuid().ToString("N"),
            At = now,
            Answer = item.Answer,
            Scope = item.Scope,
            StockTaskId = string.IsNullOrWhiteSpace(item.StockTaskId) ? null : item.StockTaskId.Trim(),
            StoreName = item.StoreName.Trim(),
            Title = item.Title.Trim(),
            Url = item.Url.Trim(),
            ImageUrl = item.ImageUrl,
            Words = item.Scope == LessonScope.Words ? ProductIdentifier.Normalize(item.Words) : string.Empty,
            InStock = item.InStock,
        };

        await _lessonRepository.WriteAsync(lessons =>
        {
            // A new answer about the same page replaces the last one, which stays in the list as undone.
            foreach (var older in lessons.Where(older => older.UndoneAt is null && older.Scope == lesson.Scope && older.Words == lesson.Words
                && older.StockTaskId == lesson.StockTaskId && older.StoreName == lesson.StoreName && older.Url == lesson.Url))
            {
                older.UndoneAt = now;
            }

            lessons.Insert(0, lesson);
        });

        return ServiceApiResponse<LessonDTO>.Success(new LessonDTO(lesson));
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<string>> UndoAsync(LessonUndoRequest item)
    {
        var found = false;
        await _lessonRepository.WriteAsync(lessons =>
        {
            if (lessons.FirstOrDefault(lesson => lesson.Id == item.Id) is { } lesson)
            {
                lesson.UndoneAt = item.Undone ? _timeProvider.GetUtcNow() : null;
                found = true;
            }
        });

        return found
            ? ServiceApiResponse<string>.Success()
            : ServiceApiResponse<string>.NotFound(await _globalizationHelper.TranslateAsync(nameof(TranslationKeys.NoRecordsFound), item.Id ?? string.Empty));
    }

    /// <inheritdoc />
    public async Task<LessonBook> BookAsync() => new(await _lessonRepository.ListAsync());

    private async Task<List<ApiValidationError>> ValidateAsync(LessonSaveRequest item)
    {
        var validationErrors = new List<ApiValidationError>();
        if (string.IsNullOrWhiteSpace(item.Title))
        {
            validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldTitle, nameof(TranslationKeys.RequiredField)));
        }

        if (string.IsNullOrWhiteSpace(item.Url))
        {
            validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldUrl, nameof(TranslationKeys.RequiredField)));
        }

        if (item.Scope == LessonScope.Words)
        {
            var words = ProductIdentifier.Normalize(item.Words ?? string.Empty);
            if (words.Length == 0)
            {
                validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldWords, nameof(TranslationKeys.RequiredField)));
            }
            else if (!$" {ProductIdentifier.Normalize(item.Title ?? string.Empty)} ".Contains($" {words} ", StringComparison.Ordinal))
            {
                validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldWords, nameof(TranslationKeys.WordsNotInTitle)));
            }

            // "Right" by words would switch every check off for a whole family of titles.
            if (item.Answer == LessonAnswer.Right)
            {
                validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldAnswer, nameof(TranslationKeys.WordsOnlyHide)));
            }
        }

        return validationErrors;
    }
}
