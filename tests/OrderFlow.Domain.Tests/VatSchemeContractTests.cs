using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class VatSchemeContractTests
{
    public static TheoryData<VatScheme, decimal> Cases => new()
    {
        { new StandardVat(), 0m },
        { new StandardVat(), 100m },
        { new StandardVat(), 12_000m },
        { new ReducedVat(), 0m },
        { new ReducedVat(), 100m },
        { new ReducedVat(), 12_000m },
        { new ReverseChargeVat(), 0m },
        { new ReverseChargeVat(), 100m },
        { new ReverseChargeVat(), 12_000m },
        { new ExportVat(), 0m },
        { new ExportVat(), 100m },
        { new ExportVat(), 12_000m },
        { new AllowanceVat(), 0m },
        { new AllowanceVat(), 100m },
        { new AllowanceVat(), 12_000m },
    };

    public static TheoryData<VatScheme, decimal> StandardQuotes => new()
    {
        { new StandardVat(), 12.58m },
        { new ReducedVat(), 4.40m },
        { new ReverseChargeVat(), 0m },
        { new ExportVat(), 0m },
        { new AllowanceVat(), 0m },
    };

    public static TheoryData<VatScheme> HighValueQuotes => new()
    {
        { new StandardVat() },
        { new ReducedVat() },
        { new ReverseChargeVat() },
        { new ExportVat() },
        { new AllowanceVat() },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_vat_scheme_returns_an_amount_between_zero_and_taxable(VatScheme scheme, decimal taxable)
    {
        decimal vat = scheme.VatFor(taxable);

        vat.Should().BeGreaterThanOrEqualTo(0m,
            $"{scheme.Name} must not charge a negative VAT amount on {taxable}");
        vat.Should().BeLessThanOrEqualTo(taxable,
            $"{scheme.Name} must not charge more VAT than the taxable amount {taxable}");
    }

    [Theory]
    [MemberData(nameof(StandardQuotes))]
    public void A_stapler_quote_uses_the_selected_vat_scheme(VatScheme scheme, decimal expectedVat)
    {
        var lines = Orders.Lines(("Stapler", 12.90m, 1));
        var rules = new QuoteRules { Vat = scheme };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, null, false, rules);

        quote.Vat.Should().Be(expectedVat);
    }

    [Theory]
    [MemberData(nameof(HighValueQuotes))]
    public void An_export_quote_over_the_customs_threshold_still_obeys_the_base_contract(VatScheme scheme)
    {
        var lines = Orders.Lines(("Desk", 12_000m, 1));
        var rules = new QuoteRules { Vat = scheme };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, null, false, rules);

        quote.Vat.Should().BeGreaterThanOrEqualTo(0m);
        quote.Total.Should().Be(quote.Net + quote.Shipping + quote.Vat);
    }
}
