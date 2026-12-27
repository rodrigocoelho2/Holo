namespace TcgStockBot.Library.Enums;

/// <summary>
/// Whether the last price of an offer can still be trusted.
/// </summary>
public enum OfferAge
{
    /// <summary>Seen in the last checks.</summary>
    Current,

    /// <summary>The store is still checked, but it hasn't shown the product for days.</summary>
    NotSeen,

    /// <summary>The store is off, so nobody knows its price now.</summary>
    StoreOff,
}
