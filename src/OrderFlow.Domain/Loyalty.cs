namespace OrderFlow.Domain;

public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (quote.Net < 0m) throw new ArgumentOutOfRangeException(nameof(quote), "Quote net cannot be negative.");
        if (rules.PointsStep <= 0m) throw new ArgumentOutOfRangeException(nameof(rules), "PointsStep must be positive.");
        if (rules.VipMultiplier < 1 || rules.MaxPoints < 0) throw new ArgumentOutOfRangeException(nameof(rules));
        if (promoApplied) return 0;
        decimal points = decimal.Floor(quote.Net / rules.PointsStep)
            * (tier == CustomerTier.VIP ? rules.VipMultiplier : 1);
        // Saturate before narrowing to Int32: a valid large quote may exceed Int32
        // even though the public loyalty result is bounded by MaxPoints.
        return points >= rules.MaxPoints ? rules.MaxPoints : decimal.ToInt32(points);
    }
}
