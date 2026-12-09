using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

/// <summary>A small in-memory implementation of the application's private persistence contract.</summary>
internal sealed class InMemoryStore : IOrderFlowStore
{
    public List<Product> Products { get; } = [];
    public List<Customer> Customers { get; } = [];
    public List<Order> Orders { get; } = [];

    public static InMemoryStore Demo()
    {
        var store = new InMemoryStore();
        store.Customers.AddRange([
            new Customer { Id = 1, Name = "Alice Koval", Email = "alice@example.com", Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine", Tier = CustomerTier.VIP },
            new Customer { Id = 2, Name = "Bob Melnyk", Email = "bob@example.com", Address = "Svobody Ave 10", City = "Lviv", Country = "Ukraine", Tier = CustomerTier.Regular },
        ]);
        store.Products.AddRange([
            new Product { Id = 6, Sku = "OFF-101", Name = "Stapler", Price = 12.90m, Stock = 40 },
            new Product { Id = 7, Sku = "OFF-102", Name = "Laptop stand", Price = 39.90m, Stock = 2 },
            new Product { Id = 8, Sku = "OFF-103", Name = "Desk lamp", Price = 45.00m, Stock = 25 },
            new Product { Id = 10, Sku = "FUR-202", Name = "Office chair", Price = 189.00m, Stock = 15 },
            new Product { Id = 12, Sku = "FUR-204", Name = "Standing desk", Price = 499.00m, Stock = 10 },
            new Product { Id = 1, Sku = "OFF-001", Name = "Paper clip", Price = 0.10m, Stock = 1000 },
        ]);
        return store;
    }

    public Task<List<Product>> SearchProductsAsync(string? q, CancellationToken ct = default) =>
        Task.FromResult(Products.Where(p => string.IsNullOrWhiteSpace(q)
            || p.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)
            || p.Sku.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Id).ToList());

    public Task<Product?> GetProductAsync(int id, CancellationToken ct = default) => Task.FromResult(Products.FirstOrDefault(p => p.Id == id));
    public Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default) => Task.FromResult(Customers.OrderBy(c => c.Id).ToList());
    public Task<Customer?> GetCustomerAsync(int id, CancellationToken ct = default) => Task.FromResult(Customers.FirstOrDefault(c => c.Id == id));
    public Task<Order?> GetOrderAsync(int id, CancellationToken ct = default) => Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));

    public Task<(List<Order> Items, int Total)> SearchOrdersAsync(int? customerId, string? q, bool caseSensitive, int page, int pageSize, CancellationToken ct = default)
    {
        IEnumerable<Order> query = Orders;
        if (customerId is not null) query = query.Where(o => o.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(o => (caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) is var comparison
                && (o.Number.Contains(q.Trim(), comparison) || (o.Customer?.Name.Contains(q.Trim(), comparison) ?? false)));
        var all = query.OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.Id).ToList();
        return Task.FromResult((all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), all.Count));
    }

    public Task<int> CountPlacedOrdersAsync(int customerId, int excludingOrderId, DateTime placedBeforeUtc, CancellationToken ct = default) =>
        Task.FromResult(Orders.Count(o => o.CustomerId == customerId && o.Id != excludingOrderId
            && o.PlacedAtUtc is not null && o.PlacedAtUtc < placedBeforeUtc && o.Status != OrderStatus.Cancelled));

    public void Add(Order order)
    {
        order.Id = Orders.Count == 0 ? 1 : Orders.Max(o => o.Id) + 1;
        Orders.Add(order);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task ResetAsync(CancellationToken ct = default)
    {
        Products.Clear(); Customers.Clear(); Orders.Clear();
        var demo = Demo();
        Products.AddRange(demo.Products); Customers.AddRange(demo.Customers);
        return Task.CompletedTask;
    }
}

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}

internal sealed record SentMessage(string To, string Subject, string Body);

internal sealed class SpyEmailSender : IEmailSender
{
    public List<SentMessage> Messages { get; } = [];
    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Messages.Add(new(to, subject, body));
        return Task.CompletedTask;
    }

    public void ShouldHaveSentOneMessageTo(string address) =>
        Messages.Should().ContainSingle().Which.To.Should().Be(address);

    public void AboutOrder(string number) =>
        Messages.Should().ContainSingle(m => m.Body.Contains(number, StringComparison.Ordinal));

    public void ShouldHaveSentNothing() => Messages.Should().BeEmpty();
}
