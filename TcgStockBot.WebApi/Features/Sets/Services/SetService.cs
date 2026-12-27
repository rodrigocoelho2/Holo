using System.Text.RegularExpressions;
using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Services;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Releases.Repositories;
using TcgStockBot.WebApi.Features.Sets.Models.DTOs;
using TcgStockBot.WebApi.Features.Sets.Models.Entities;
using TcgStockBot.WebApi.Features.Sets.Repositories;

namespace TcgStockBot.WebApi.Features.Sets.Services;

/// <summary>
/// Merges the built-in sets with the releases: a release with the name (or an alias) of a built-in set of the same
/// game adds its aliases, date and watched task to it; any other release is a set of its own. The game in front of a
/// release name ("Pokémon — Delta Reign") is not part of the set name.
/// The sets learned from the stores come last, and only while no other set has their name.
/// </summary>
/// <param name="setRepository">The built-in sets.</param>
/// <param name="releaseRepository">The releases.</param>
/// <param name="learnedSetRepository">What was learned from the stores.</param>
/// <param name="globalizationHelper">Translations.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed partial class SetService(
    ISetRepository setRepository,
    IReleaseRepository releaseRepository,
    ILearnedSetRepository? learnedSetRepository = null,
    IGlobalizationHelper? globalizationHelper = null,
    TimeProvider? timeProvider = null) : ISetService
{
    /// <summary>Prefix of the ids of sets that come from a release.</summary>
    internal const string ReleasePrefix = "rel-";

    /// <summary>Prefix of the ids of sets learned from the stores.</summary>
    internal const string LearnedPrefix = "new-";

    private readonly ISetRepository _setRepository = setRepository;
    private readonly IReleaseRepository _releaseRepository = releaseRepository;

    /// <inheritdoc />
    public async Task<SetLookup> LookupAsync()
    {
        var (sets, taskSets) = await MergeAsync();
        var learned = learnedSetRepository is null ? new LearnedData() : await learnedSetRepository.GetAsync();
        AddLearned(sets, learned);
        return new SetLookup(sets, taskSets, learned.Names);
    }

    /// <inheritdoc />
    public async Task<List<TcgSet>> ListAsync() => (await MergeAsync()).Sets;

    /// <inheritdoc />
    public async Task<ServiceApiResponse<List<SetDTO>>> CatalogAsync()
    {
        var (sets, _) = await MergeAsync();
        var learned = learnedSetRepository is null ? new LearnedData() : await learnedSetRepository.GetAsync();
        AddLearned(sets, learned);
        var bySetId = learned.Sets.ToDictionary(static set => set.Id, StringComparer.OrdinalIgnoreCase);

        return ServiceApiResponse<List<SetDTO>>.Success(
        [
            .. sets.Select(set => new SetDTO(set, set.Learned ? bySetId.GetValueOrDefault(set.Id) : null))
                .OrderByDescending(static set => set.Learned).ThenByDescending(static set => set.ReleaseDate ?? DateOnly.MaxValue),
            .. learned.Sets.Where(static set => set.Rejected).Select(static set => new SetDTO(set)),
        ]);
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<string>> RejectAsync(SetRejectRequest item)
    {
        var found = false;
        if (learnedSetRepository is not null && !string.IsNullOrWhiteSpace(item.Id))
        {
            await learnedSetRepository.WriteAsync(data =>
            {
                foreach (var set in data.Sets.Where(set => set.Id.Equals(item.Id.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    set.Rejected = item.Rejected;
                    found = true;
                }
            });
        }

        return found
            ? ServiceApiResponse<string>.Success()
            : ServiceApiResponse<string>.NotFound(await (globalizationHelper ?? new GlobalizationHelper()).TranslateAsync(nameof(TranslationKeys.NoRecordsFound), item.Id ?? string.Empty));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> LearnAsync(IReadOnlyCollection<(string Store, string Title)> listings)
    {
        if (learnedSetRepository is null || listings.Count == 0)
        {
            return [];
        }

        var (sets, _) = await MergeAsync();
        var known = new SetLookup(sets).Catalog;
        var learned = SetNameLearner.Learn(listings, known);
        var added = new List<string>();

        await learnedSetRepository.WriteAsync(data =>
        {
            data.Names = new Dictionary<string, TcgGame>(learned.Names);
            foreach (var found in learned.Sets)
            {
                var id = $"{LearnedPrefix}{found.Game}-{found.Name.Replace(' ', '-')}".ToLowerInvariant();
                if (data.Sets.FirstOrDefault(set => set.Id == id) is { } existing)
                {
                    existing.Stores = found.Stores;
                    continue;
                }

                data.Sets.Add(new LearnedSet { Id = id, Name = found.Title, Game = found.Game, Stores = found.Stores, LearnedAt = (timeProvider ?? TimeProvider.System).GetUtcNow() });
                added.Add(found.Title);
            }
        });

        return added;
    }

    /// <summary>Adds the learned sets that nobody rejected and no other list has by now.</summary>
    private static void AddLearned(List<TcgSet> sets, LearnedData learned)
    {
        foreach (var item in learned.Sets.Where(static set => !set.Rejected))
        {
            var phrase = ProductIdentifier.Normalize(item.Name);
            var known = sets.FirstOrDefault(set => set.Game == item.Game && SetLookup.Phrases(set).Any(other => ProductIdentifier.Normalize(other) == phrase));
            if (known is null)
            {
                sets.Add(new TcgSet { Id = item.Id, Name = item.Name, Game = item.Game, Learned = true });
            }
            else
            {
                known.OldIds.Add(item.Id);
            }
        }
    }

    private async Task<(List<TcgSet> Sets, Dictionary<string, TcgSet> TaskSets)> MergeAsync()
    {
        var sets = await _setRepository.ListAsync();
        var builtIn = new SetLookup(sets);
        var taskSets = new Dictionary<string, TcgSet>(StringComparer.OrdinalIgnoreCase);

        foreach (var release in await _releaseRepository.ListAsync())
        {
            var name = SetName(release.Name);
            if (name.Length == 0)
            {
                continue;
            }

            // The same set: a name or alias that is a built-in set's phrase, or names one ("Pokémon — Pitch Black").
            var phrases = new[] { name }.Concat(release.Aliases).Select(Phrase).Where(static phrase => phrase.Length > 0).ToList();
            var set = sets.FirstOrDefault(set => set.Game == release.Game && !set.Id.StartsWith(ReleasePrefix, StringComparison.Ordinal)
                    && SetLookup.Phrases(set).Any(phrases.Contains))
                ?? (builtIn.Find(release.Game, release.Name) is { Series: false } named ? named : null);

            if (set is null)
            {
                set = new TcgSet { Id = ReleasePrefix + release.Id, Name = name, Game = release.Game };
                sets.Add(set);
            }

            set.ReleaseDate = release.ReleaseDate;
            set.ReleaseId = release.Id;
            set.OldIds.Add(ReleasePrefix + release.Id);
            set.Aliases = [.. set.Aliases.Concat(release.Aliases).Append(name).Where(static alias => !string.IsNullOrWhiteSpace(alias))
                .DistinctBy(Phrase)];

            if (!string.IsNullOrWhiteSpace(release.StockTaskId))
            {
                taskSets[release.StockTaskId] = set;
            }
        }

        return (sets, taskSets);
    }

    /// <summary>"Pokémon — Delta Reign" → "Delta Reign"; "One Piece OP-15" → "OP-15".</summary>
    internal static string SetName(string releaseName) => GamePrefix().Replace(releaseName.Trim(), string.Empty).Trim();

    private static string Phrase(string text) => string.Join(' ', TextNormalizer.Words(text));

    [GeneratedRegex(@"^(pok[eé]mon( tcg)?|one piece( card game| tcg)?|riftbound|cyberpunk( tcg)?|lorcana|magic( the gathering)?|mtg)\s*[—–:\-]?\s*", RegexOptions.IgnoreCase)]
    private static partial Regex GamePrefix();
}
