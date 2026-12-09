using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

public class OrderServiceTests
{
    private static readonly DateTime T0 = new(2026, 3, 10, 9, 30, 0, DateTimeKind.Utc);
    private static readonly PricingRules Rules = new();
    private static readonly VariantOptions Variant = new() { Number = 18 };

    private static (OrderService Sut, InMemoryStore Store, SpyEmailSender Mail, FixedClock Clock) Setup(DateTime? now = null, VariantOptions? variant = null)
    {
        var store = InMemoryStore.Demo();
        var mail = new SpyEmailSender();
        var clock = new FixedClock(now ?? T0);
        return (new OrderService(store, mail, clock, variant ?? Variant, Rules, new StockGate()), store, mail, clock);
    }

    private static Order Stored(InMemoryStore store, OrderStatus status, string? promo = null, params (int ProductId, int Quantity)[] lines)
    {
        var customer = store.Customers.Single(c => c.Id == 2);
        var order = new Order { Id = 10, Number = "OF-20260310-09300042", CustomerId = 2, Customer = customer,
            Status = status, PromoCode = promo, CreatedAtUtc = T0.AddDays(-1),
            PlacedAtUtc = status >= OrderStatus.Placed ? T0.AddMinutes(-1) : null,
            PaidAtUtc = status >= OrderStatus.Paid ? T0 : null };
        foreach (var (id, quantity) in lines)
        {
            var product = store.Products.Single(p => p.Id == id);
            order.Lines.Add(new OrderLine { ProductId = id, Product = product, ProductName = product.Name,
                UnitPrice = product.Price, Quantity = quantity });
        }
        store.Orders.Add(order);
        return order;
    }

    [Fact]
    public async Task Creating_an_order_persists_customer_lines_and_normalized_code()
    {
        var (sut, store, _, _) = Setup();

        var result = await sut.CreateAsync(2, " welcome ", [(6, 1), (8, 2)], true);

        store.Orders.Should().ContainSingle().Which.Should().BeSameAs(result);
        result.Id.Should().BePositive();
        result.Customer.Should().BeSameAs(store.Customers.Single(c => c.Id == 2));
        result.PromoCode.Should().Be("WELCOME");
        result.Lines.Select(l => l.Quantity).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Repeating_a_product_merges_its_quantity_on_the_public_creation_path()
    {
        var (sut, _, _, _) = Setup();

        var result = await sut.CreateAsync(2, null, [(6, 2), (6, 3)], true);

        result.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task Adding_a_line_to_a_placed_order_is_refused_without_changing_the_order()
    {
        var (sut, store, _, _) = Setup();
        var order = Stored(store, OrderStatus.Placed, null, (6, 1));

        Func<Task> act = () => sut.AddLineAsync(order.Id, 8, 1, true);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Lines can only be added to a draft order.");
        order.Lines.Should().ContainSingle();
    }

    [Fact]
    public async Task Placing_an_order_reduces_stock_and_emails_the_customer()
    {
        var (sut, store, mail, _) = Setup();
        var stapler = store.Products.Single(p => p.Id == 6);
        Stored(store, OrderStatus.Draft, null, (6, 2));

        await sut.PlaceAsync(10);

        stapler.Stock.Should().Be(38);
        store.Orders.Single(o => o.Id == 10).Status.Should().Be(OrderStatus.Placed);
        mail.ShouldHaveSentOneMessageTo("bob@example.com");
        mail.AboutOrder("OF-20260310-09300042");
    }

    [Fact]
    public async Task Placing_an_order_over_available_stock_fails_without_sending_mail_or_changing_stock()
    {
        var (sut, store, mail, _) = Setup();
        var product = store.Products.Single(p => p.Id == 7);
        Stored(store, OrderStatus.Draft, null, (7, 3));

        Func<Task> act = () => sut.PlaceAsync(10);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Not enough stock for Laptop stand: 2 available.");
        product.Stock.Should().Be(2);
        mail.ShouldHaveSentNothing();
    }

    [Fact]
    public async Task An_expired_draft_cannot_be_placed()
    {
        var (sut, store, _, clock) = Setup(T0.AddDays(30).AddSeconds(1));
        var order = Stored(store, OrderStatus.Draft, null, (6, 1));
        order.CreatedAtUtc = T0;

        Func<Task> act = () => sut.PlaceAsync(10);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*expired*");
        clock.UtcNow.Should().Be(T0.AddDays(30).AddSeconds(1));
    }

    [Fact]
    public async Task A_draft_exactly_thirty_days_old_can_be_placed()
    {
        var (sut, store, _, clock) = Setup(T0.AddDays(30));
        var order = Stored(store, OrderStatus.Draft, null, (6, 1));
        order.CreatedAtUtc = T0;

        await sut.PlaceAsync(10);

        order.Status.Should().Be(OrderStatus.Placed);
        order.PlacedAtUtc.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task Paying_a_first_order_applies_the_promo_and_volume_discounts()
    {
        var (sut, _, _, _) = Setup();
        var order = await sut.CreateAndPlaceAsync(2, "WELCOME", [(12, 3)], CancellationToken.None);

        await sut.PayAsync(order.Id);

        order.Invoice.Should().NotBeNull();
        order.Invoice!.Discount.Should().Be(224.55m);
        order.Status.Should().Be(OrderStatus.Paid);
    }

    [Fact]
    public async Task Paying_a_later_order_with_the_code_applies_only_the_volume_discount()
    {
        var configured18 = new VariantOptions { Number = 18, Enabled = new HashSet<string>(["D14"]) };
        var (sut, _, _, clock) = Setup(variant: configured18);
        var first = await sut.CreateAndPlaceAsync(2, "WELCOME", [(12, 3)], CancellationToken.None);
        clock.UtcNow = T0.AddMinutes(1);
        var later = await sut.CreateAndPlaceAsync(2, "WELCOME", [(12, 3)], CancellationToken.None);

        await sut.PayAsync(later.Id);

        first.Status.Should().Be(OrderStatus.Placed);
        later.Invoice!.Discount.Should().Be(149.70m);
    }

    [Fact]
    public async Task Shipping_a_paid_order_sets_status_and_time()
    {
        var (sut, store, _, clock) = Setup();
        var order = Stored(store, OrderStatus.Paid, null, (6, 1));

        await sut.ShipAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task Cancelling_a_placed_order_restores_stock_and_records_the_cancellation()
    {
        var (sut, store, _, clock) = Setup();
        var stapler = store.Products.Single(p => p.Id == 6);
        stapler.Stock = 38;
        var order = Stored(store, OrderStatus.Placed, null, (6, 2));

        await sut.CancelAsync(order.Id);

        order.Status.Should().Be(OrderStatus.Cancelled);
        order.CancelledAtUtc.Should().Be(clock.UtcNow);
        stapler.Stock.Should().Be(40);
    }

    [Fact]
    public async Task A_shipped_order_cannot_be_cancelled_when_the_variant_disallows_it()
    {
        var (sut, store, _, _) = Setup();
        var order = Stored(store, OrderStatus.Shipped, null, (6, 1));

        Func<Task> act = () => sut.CancelAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("A shipped order cannot be cancelled.");
        order.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public async Task Totals_use_the_stored_customer_tier_when_the_order_has_no_customer()
    {
        var (sut, store, _, _) = Setup();
        var order = new Order { Id = 11, CustomerId = 1, Status = OrderStatus.Draft,
            Lines = { new OrderLine { ProductId = 12, ProductName = "Standing desk", UnitPrice = 499m, Quantity = 2 },
                      new OrderLine { ProductId = 10, ProductName = "Office chair", UnitPrice = 189m, Quantity = 1 },
                      new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
                      new OrderLine { ProductId = 1, ProductName = "Paper clip", UnitPrice = .10m, Quantity = 1 } } };

        var totals = await sut.TotalsAsync(order);

        store.Customers.Should().Contain(c => c.Id == 1);
        totals.Discount.Should().Be(180m);
    }

    [Fact]
    public async Task The_code_counts_on_a_customers_first_order()
    {
        var (sut, store, _, _) = Setup();
        var order = Stored(store, OrderStatus.Placed, "WELCOME", (6, 1));
        order.PlacedAtUtc = T0;

        (await sut.PromoAppliesAsync(order)).Should().BeTrue();
    }

    [Fact]
    public async Task The_code_does_not_count_when_an_earlier_order_was_placed()
    {
        var (sut, store, _, _) = Setup();
        var prior = Stored(store, OrderStatus.Placed, null, (6, 1));
        prior.Id = 9;
        prior.PlacedAtUtc = T0.AddMinutes(-2);
        var current = Stored(store, OrderStatus.Placed, "WELCOME", (6, 1));
        current.PlacedAtUtc = T0;

        (await sut.PromoAppliesAsync(current)).Should().BeFalse();
    }

    [Fact]
    public async Task Creating_an_order_for_an_unknown_customer_reports_not_found()
    {
        var (sut, _, _, _) = Setup();

        Func<Task> act = () => sut.CreateAsync(999, null, [(6, 1)], true);

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("Customer not found.");
    }

    [Fact]
    public async Task A_new_order_number_has_the_promised_date_time_and_two_digit_suffix()
    {
        var (sut, _, _, _) = Setup();

        var order = await sut.CreateAsync(2, null, [(6, 1)], true);

        order.Number.Should().MatchRegex(@"^OF-20260310-093000\d{2}$");
        order.CreatedAtUtc.Should().Be(T0);
    }
}
