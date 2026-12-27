using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Features.Sets.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Sets.Services;

/// <summary>
/// The sets of every game: the built-in list plus the releases.
/// </summary>
internal interface ISetService
{
    /// <summary>
    /// Builds the lookup that finds the set of a product title.
    /// </summary>
    /// <returns>The lookup.</returns>
    Task<SetLookup> LookupAsync();

    /// <summary>
    /// Lists every set: the built-in ones (with what the releases add) and the ones only a release names.
    /// </summary>
    /// <returns>The sets; <see cref="Models.Entities.TcgSet.ReleaseId"/> tells which ones a release covers.</returns>
    Task<List<Models.Entities.TcgSet>> ListAsync();

    /// <summary>
    /// Lists every set for the guided search, the learned ones included.
    /// </summary>
    /// <returns>The sets, newest first.</returns>
    Task<ServiceApiResponse<List<SetDTO>>> CatalogAsync();

    /// <summary>
    /// Says that a learned set is not one, or takes that back.
    /// </summary>
    /// <param name="item">The set and the answer.</param>
    /// <returns>Success, or not found.</returns>
    Task<ServiceApiResponse<string>> RejectAsync(SetRejectRequest item);

    /// <summary>
    /// Learns new sets and names from what the stores are selling.
    /// </summary>
    /// <param name="listings">Store and title of every result.</param>
    /// <returns>The names of the sets learned now.</returns>
    Task<IReadOnlyList<string>> LearnAsync(IReadOnlyCollection<(string Store, string Title)> listings);
}
