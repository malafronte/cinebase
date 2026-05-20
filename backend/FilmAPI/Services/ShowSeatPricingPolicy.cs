using FilmAPI.Model;

namespace FilmAPI.Services;

internal static class ShowSeatPricingPolicy
{
    public static IReadOnlyList<SeatCategory> SupportedCategories { get; } =
        Enum.GetValues<SeatCategory>().OrderBy(category => (int)category).ToList();

    public static IReadOnlyList<ShowSeatPrice> BuildDefaults(int showId, decimal basePrice)
    {
        var normalized = TicketPriceNormalizer.NormalizeUnitPrice(basePrice);
        return new List<ShowSeatPrice>
        {
            new() { ShowId = showId, SeatCategory = SeatCategory.Platea, PrezzoBase = normalized },
            new() { ShowId = showId, SeatCategory = SeatCategory.Galleria, PrezzoBase = normalized },
            new() { ShowId = showId, SeatCategory = SeatCategory.Vip, PrezzoBase = Math.Round(normalized * 1.20m, 2, MidpointRounding.AwayFromZero) },
            new() { ShowId = showId, SeatCategory = SeatCategory.Access, PrezzoBase = Math.Round(normalized * 0.80m, 2, MidpointRounding.AwayFromZero) }
        };
    }

    public static ShowSeatPrice BuildDefaultForCategory(int showId, SeatCategory category, decimal basePrice)
    {
        var normalized = TicketPriceNormalizer.NormalizeUnitPrice(basePrice);
        return category switch
        {
            SeatCategory.Platea => new ShowSeatPrice { ShowId = showId, SeatCategory = SeatCategory.Platea, PrezzoBase = normalized },
            SeatCategory.Galleria => new ShowSeatPrice { ShowId = showId, SeatCategory = SeatCategory.Galleria, PrezzoBase = normalized },
            SeatCategory.Vip => new ShowSeatPrice { ShowId = showId, SeatCategory = SeatCategory.Vip, PrezzoBase = Math.Round(normalized * 1.20m, 2, MidpointRounding.AwayFromZero) },
            SeatCategory.Access => new ShowSeatPrice { ShowId = showId, SeatCategory = SeatCategory.Access, PrezzoBase = Math.Round(normalized * 0.80m, 2, MidpointRounding.AwayFromZero) },
            _ => throw new ArgumentOutOfRangeException(nameof(category), $"Categoria posto non supportata: {category}")
        };
    }

    public static IReadOnlyDictionary<SeatCategory, decimal> BuildResolvedPriceMap(IEnumerable<ShowSeatPrice>? seatPrices, decimal basePrice)
    {
        var resolved = SupportedCategories.ToDictionary(
            category => category,
            category => BuildDefaultForCategory(0, category, basePrice).PrezzoBase);

        if (seatPrices == null)
            return resolved;

        foreach (var seatPrice in seatPrices)
        {
            resolved[seatPrice.SeatCategory] = TicketPriceNormalizer.NormalizeUnitPrice(seatPrice.PrezzoBase);
        }

        return resolved;
    }

    public static SeatCategory InferSeatCategoryFromSettoreAndWheelchair(string settore, bool isWheelchair)
    {
        if (isWheelchair)
            return SeatCategory.Access;

        var normalized = (settore ?? string.Empty).Trim().ToUpperInvariant();

        if (normalized.StartsWith("ACCESS"))
            return SeatCategory.Access;

        if (normalized.StartsWith("VIP"))
            return SeatCategory.Vip;

        if (normalized.StartsWith("GALLERIA"))
            return SeatCategory.Galleria;

        return SeatCategory.Platea;
    }
}
