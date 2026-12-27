using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Services;
using TcgStockBot.Library.Text;
using TcgStockBot.Library.Validation;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Finders.Models.DTOs;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Repositories;
using TcgStockBot.WebApi.Features.Stores.Services;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.Finders.Services;

/// <summary>
/// The guided search: game, set, format and language, with the same matcher as the bot.
/// </summary>
internal interface IFinderService
{
    /// <summary>
    /// Searches one store of the list.
    /// </summary>
    /// <param name="item">The store and what to look for.</param>
    /// <returns>Everything the store returned, each with its verdict and the reasons.</returns>
    Task<ServiceApiResponse<List<ListingReportDTO>>> SearchAsync(FinderSearchRequest item);

    /// <summary>
    /// Reads a free text as a guided search.
    /// </summary>
    /// <param name="item">The text.</param>
    /// <returns>What it says.</returns>
    Task<ServiceApiResponse<FinderReadDTO>> ReadAsync(FinderReadRequest item);
}

/// <summary>
/// Default <see cref="IFinderService"/>.
/// </summary>
/// <param name="storeRepository">Stores.</param>
/// <param name="storeAdapterResolver">Platform adapters.</param>
/// <param name="matcherFactory">Builds the matcher.</param>
/// <param name="globalizationHelper">Translations.</param>
/// <param name="logger">Logger.</param>
internal sealed class FinderService(
    IStoreRepository storeRepository,
    IStoreAdapterResolver storeAdapterResolver,
    IProductMatcherFactory matcherFactory,
    IGlobalizationHelper globalizationHelper,
    ILogger<FinderService> logger) : IFinderService
{
    private const string FieldStoreName = "StoreName";
    private const string FieldQuery = "Query";

    /// <inheritdoc />
    public async Task<ServiceApiResponse<List<ListingReportDTO>>> SearchAsync(FinderSearchRequest item)
    {
        var validationErrors = new List<ApiValidationError>();
        if (string.IsNullOrWhiteSpace(item.StoreName))
        {
            validationErrors.Add(await globalizationHelper.ValidationErrorAsync(FieldStoreName, nameof(TranslationKeys.RequiredField)));
        }

        if (string.IsNullOrWhiteSpace(item.Query))
        {
            validationErrors.Add(await globalizationHelper.ValidationErrorAsync(FieldQuery, nameof(TranslationKeys.RequiredField)));
        }

        if (validationErrors.Count > 0)
        {
            return ServiceApiResponse<List<ListingReportDTO>>
                .ValidationProblems(await globalizationHelper.TranslateAsync(nameof(TranslationKeys.ValidationProblems))).AddErrorRange(validationErrors);
        }

        var store = await storeRepository.GetAsync(item.StoreName.Trim());
        if (store is null)
        {
            return ServiceApiResponse<List<ListingReportDTO>>.NotFound(await globalizationHelper.TranslateAsync(nameof(TranslationKeys.NoRecordsFound), item.StoreName));
        }

        // A task with no price limit: here only what the product is matters.
        var wish = new StockTask { Game = item.Game, SetIds = item.SetIds ?? [], Kinds = item.Kinds ?? [], Language = item.Language, MaxPrice = decimal.MaxValue };
        var matcher = await matcherFactory.CreateAsync();

        try
        {
            var listings = await storeAdapterResolver.Resolve(store).SearchAsync(store, item.Query.Trim(), CancellationToken.None);
            return ServiceApiResponse<List<ListingReportDTO>>.Success(listings.Select(listing =>
            {
                var verdict = matcher.Evaluate(wish, listing, store.UnmarkedLanguage);
                return new ListingReportDTO
                {
                    Title = listing.Title,
                    Url = listing.Url.AbsoluteUri,
                    Price = listing.Price,
                    InStock = listing.InStock,
                    Language = verdict.Identity.Language,
                    Outcome = verdict.Outcome,
                    Reasons = verdict.Reasons,
                    SetId = verdict.Identity.Set?.SetId,
                    ProductId = listing.ProductId,
                    Currency = listing.Currency,
                    Seller = listing.Seller,
                    ImageUrl = listing.ImageUrl,
                    PreOrder = listing.PreOrder || PreOrderDetector.IsPreOrder(listing.Title),
                    Kind = verdict.Identity.Kind.Code,
                    KindLabel = verdict.Identity.Kind.Label,
                    Msrp = verdict.Price.Msrp?.Price,
                };
            }).ToList());
        }
        catch (Exception exception)
        {
            // Any failure (store blocking us, unexpected JSON/HTML, bad data) is reported to the dashboard, never a 500.
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning("Guided search failed on {Store}: {Error}", store.Name, exception.Message);

            var message = await StoreFailure.DescribeAsync(exception, globalizationHelper);
            return ServiceApiResponse<List<ListingReportDTO>>.ValidationProblems(message).AddError(FieldStoreName, message);
        }
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<FinderReadDTO>> ReadAsync(FinderReadRequest item)
    {
        var matcher = await matcherFactory.CreateAsync();
        var identity = matcher.Sets.Identifier.Identify(item.Text ?? string.Empty);
        return ServiceApiResponse<FinderReadDTO>.Success(new FinderReadDTO
        {
            Game = identity.Game,
            SetId = identity.Set?.SetId,
            Kind = identity.Kind == ProductKindClassifier.Other ? null : identity.Kind.Code,
            Language = identity.Languages.Contains(ProductIdentifier.Japanese) || identity.AsianSet ? TaskLanguage.Japanese : TaskLanguage.English,
        });
    }
}
