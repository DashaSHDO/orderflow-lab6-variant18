using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class LoyaltyTests
{
    private static Quote QuoteAt(decimal net) => new(net, 0m, net, 0, 0m, 0m, net);

    [Fact]
    public void An_empty_quote_earns_no_points()
    {
        int points = Loyalty.PointsFor(default, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void A_regular_customer_earns_one_point_for_one_full_step()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep), CustomerTier.Regular, false, Policy.Loyalty);

        points.Should().Be(1);
    }

    [Fact]
    public void Only_full_steps_count_when_the_net_amount_has_a_remainder()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep * 2 + 0.99m), CustomerTier.Regular, false, Policy.Loyalty);

        points.Should().Be(2);
    }

    [Fact]
    public void A_net_amount_below_one_full_step_earns_no_points()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep - 0.01m), CustomerTier.Regular, false, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void A_vip_multiplies_the_regular_points_by_the_variant_factor()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep), CustomerTier.VIP, false, Policy.Loyalty);

        points.Should().Be(Policy.Loyalty.VipMultiplier);
    }

    [Fact]
    public void Earning_the_promo_rate_disables_loyalty_points()
    {
        int points = Loyalty.PointsFor(QuoteAt(100m), CustomerTier.VIP, promoApplied: true, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void A_regular_quote_does_not_exceed_the_points_cap()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep * (Policy.Loyalty.MaxPoints + 1)), CustomerTier.Regular, false, Policy.Loyalty);

        points.Should().Be(Policy.Loyalty.MaxPoints);
    }

    [Fact]
    public void The_points_cap_is_applied_after_the_vip_multiplier()
    {
        int points = Loyalty.PointsFor(QuoteAt(Policy.Loyalty.PointsStep * Policy.Loyalty.MaxPoints), CustomerTier.VIP, false, Policy.Loyalty);

        points.Should().Be(Policy.Loyalty.MaxPoints);
    }

    [Fact]
    public void A_negative_net_amount_is_rejected_as_a_contract_violation()
    {
        Action act = () => Loyalty.PointsFor(QuoteAt(-0.01m), CustomerTier.Regular, false, Policy.Loyalty);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quote");
    }
}

