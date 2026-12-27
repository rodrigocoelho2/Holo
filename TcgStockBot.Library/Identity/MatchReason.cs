using TcgStockBot.Library.Enums;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// Why a listing is shown, hidden or left for the owner to decide.
/// </summary>
/// <param name="Code">The reason.</param>
/// <param name="Detail">The words, format, set or language it is about; empty when the code says it all.</param>
/// <param name="Proof">How the game was told (<see cref="MatchReasonCode.Game"/> only).</param>
public sealed record MatchReason(MatchReasonCode Code, string Detail = "", GameProof? Proof = null);
