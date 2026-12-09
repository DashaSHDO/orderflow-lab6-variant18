namespace OrderFlow.Domain;

/// <summary>Parameters of the approved loyalty-points policy.</summary>
public sealed class LoyaltyRules
{
    /// <summary>The net amount that earns one point.</summary>
    public decimal PointsStep { get; init; } = 10m;
    /// <summary>The factor applied to a VIP customer's base points.</summary>
    public int VipMultiplier { get; init; } = 2;
    /// <summary>The maximum number of points awarded for one quote, after the tier multiplier.</summary>
    public int MaxPoints { get; init; } = 500;
}

/// <summary>Computes the loyalty points earned by a quote.</summary>
public static class Loyalty
{
    /// <summary>Calculates whole points from a quote's net amount under the loyalty policy.</summary>
    /// <param name="quote">A quote with a non-negative net amount.</param>
    /// <param name="tier">The customer's tier.</param>
    /// <param name="promoApplied">Whether the promo code earned its rate for this quote.</param>
    /// <param name="rules">The policy parameters to apply.</param>
    /// <returns>Zero when the promo applies, or the capped whole points otherwise.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quote"/> has a negative net amount.</exception>
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quote.Net, nameof(quote));
        if (promoApplied)
            return 0;

        return Math.Min(PointsBeforeCap(quote.Net, tier, rules), rules.MaxPoints);
    }

    private static int PointsBeforeCap(decimal net, CustomerTier tier, LoyaltyRules rules)
    {
        int basePoints = (int)(net / rules.PointsStep);
        return tier == CustomerTier.VIP ? basePoints * rules.VipMultiplier : basePoints;
    }
}
