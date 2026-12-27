using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Services;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Targets.Models.DTOs;
using TcgStockBot.WebApi.Features.Targets.Models.Entities;
using TcgStockBot.WebApi.Features.Targets.Repositories;

namespace TcgStockBot.WebApi.Features.Targets.Services;

/// <summary>
/// The prices the owner waits for: an offer at or below one alerts, whatever the price rule of the watch says.
/// </summary>
internal interface ITargetService
{
    /// <summary>
    /// Lists the prices to wait for.
    /// </summary>
    /// <returns>The targets that count.</returns>
    Task<ServiceApiResponse<List<PriceTargetDTO>>> ListAsync();

    /// <summary>
    /// Sets the price of a product, or removes it.
    /// </summary>
    /// <param name="item">The product and the price.</param>
    /// <returns>Success, or the validation problems.</returns>
    Task<ServiceApiResponse<string>> SaveAsync(PriceTargetSaveRequest item);

    /// <summary>
    /// The prices to wait for, by product key.
    /// </summary>
    /// <returns>The prices.</returns>
    Task<IReadOnlyDictionary<string, decimal>> PricesAsync();
}

/// <summary>
/// Default <see cref="ITargetService"/>.
/// </summary>
/// <param name="targetRepository">The targets.</param>
/// <param name="globalizationHelper">Translations.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class TargetService(
    ITargetRepository targetRepository,
    IGlobalizationHelper globalizationHelper,
    TimeProvider timeProvider) : ITargetService
{
    private const string FieldProductKey = "ProductKey";
    private const string FieldPrice = "Price";

    private readonly ITargetRepository _targetRepository = targetRepository;
    private readonly IGlobalizationHelper _globalizationHelper = globalizationHelper;
    private readonly TimeProvider _timeProvider = timeProvider;

    /// <inheritdoc />
    public async Task<ServiceApiResponse<List<PriceTargetDTO>>> ListAsync() =>
        ServiceApiResponse<List<PriceTargetDTO>>.Success([.. (await ActiveAsync()).OrderByDescending(static target => target.SetAt).Select(static target => new PriceTargetDTO(target))]);

    /// <inheritdoc />
    public async Task<ServiceApiResponse<string>> SaveAsync(PriceTargetSaveRequest item)
    {
        var key = (item.ProductKey ?? string.Empty).Trim().ToLowerInvariant();
        var validationErrors = new List<ApiValidationError>();
        if (key.Length == 0)
        {
            validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldProductKey, nameof(TranslationKeys.RequiredField)));
        }
        else if (item.Price is not null && !ProductKeys.IsExact(key))
        {
            validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldProductKey, nameof(TranslationKeys.TargetNeedsOneProduct)));
        }

        if (item.Price is <= 0)
        {
            validationErrors.Add(await _globalizationHelper.ValidationErrorAsync(FieldPrice, nameof(TranslationKeys.GreaterThen0)));
        }

        if (validationErrors.Count > 0)
        {
            return ServiceApiResponse<string>
                .ValidationProblems(await _globalizationHelper.TranslateAsync(nameof(TranslationKeys.ValidationProblems)))
                .AddErrorRange(validationErrors);
        }

        var now = _timeProvider.GetUtcNow();
        await _targetRepository.WriteAsync(targets =>
        {
            foreach (var older in targets.Where(target => target.RemovedAt is null && target.ProductKey == key))
            {
                older.RemovedAt = now;
            }

            if (item.Price is { } price)
            {
                targets.Insert(0, new PriceTarget { ProductKey = key, Title = (item.Title ?? string.Empty).Trim(), Price = Math.Round(price, 2), SetAt = now });
            }
        });

        return ServiceApiResponse<string>.Success();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, decimal>> PricesAsync() =>
        (await ActiveAsync()).DistinctBy(static target => target.ProductKey).ToDictionary(static target => target.ProductKey, static target => target.Price, StringComparer.OrdinalIgnoreCase);

    private async Task<List<PriceTarget>> ActiveAsync() =>
        [.. (await _targetRepository.ListAsync()).Where(static target => target.RemovedAt is null)];
}
