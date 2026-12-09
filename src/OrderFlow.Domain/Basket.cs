using System.Diagnostics;

namespace OrderFlow.Domain;

/// <summary>
/// Lines of an intended order collected before its quote is computed. Each product occurs on at most one line;
/// adding the same product increases that line's quantity.
/// </summary>
public sealed class Basket
{
    private readonly List<OrderLine> _lines = new();

    /// <summary>The lines, one per product, in the order the products were first added.</summary>
    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>The number of items over all lines.</summary>
    public int ItemCount => _lines.Sum(l => l.Quantity);

    /// <summary>The sum of unit price × quantity over the lines.</summary>
    public decimal Subtotal => _lines.Sum(l => l.UnitPrice * l.Quantity);

    /// <summary>
    /// Adds a positive quantity of a valid catalog product. If the product is already present, its quantity is
    /// increased and its original line and position are retained.
    /// </summary>
    /// <param name="product">A non-null product with a positive identifier and non-negative price.</param>
    /// <param name="quantity">A positive number of items.</param>
    /// <exception cref="ArgumentNullException"><paramref name="product"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The product identifier, price, or quantity is invalid.</exception>
    public void Add(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(product.Id);
        ArgumentOutOfRangeException.ThrowIfNegative(product.Price);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        var line = _lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (line is null)
            _lines.Add(new OrderLine
            {
                ProductId = product.Id, Product = product, ProductName = product.Name, UnitPrice = product.Price, Quantity = quantity,
            });
        else
            line.Quantity += quantity;

        AssertInvariant();
        Debug.Assert(_lines.Any(l => l.ProductId == product.Id));
    }

    /// <summary>Sets the positive quantity on an existing product line.</summary>
    /// <param name="productId">The positive identifier of a product already in this basket.</param>
    /// <param name="quantity">The positive replacement quantity.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="productId"/> or <paramref name="quantity"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">The product does not have a line in this basket.</exception>
    public void ChangeQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(productId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        var line = _lines.FirstOrDefault(l => l.ProductId == productId)
            ?? throw new InvalidOperationException($"Product {productId} is not in the basket.");
        line.Quantity = quantity;

        AssertInvariant();
        Debug.Assert(line.Quantity == quantity);
    }

    /// <summary>Removes the product line if present. An absent product is a harmless no-op.</summary>
    /// <param name="productId">The positive identifier of a product.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="productId"/> is not positive.</exception>
    public void Remove(int productId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(productId);
        _lines.RemoveAll(l => l.ProductId == productId);

        AssertInvariant();
        Debug.Assert(_lines.All(l => l.ProductId != productId));
    }

    /// <summary>The quote of the basket under the given policy, for a customer of the given tier.</summary>
    public Quote QuoteFor(CustomerTier tier, string? promoCode, bool isFirstOrder, QuoteRules rules) =>
        Quoting.Calculate(_lines, tier, promoCode, isFirstOrder, rules);

    private void AssertInvariant()
    {
        Debug.Assert(_lines.Select(l => l.ProductId).Distinct().Count() == _lines.Count,
            "A basket has at most one line for each product.");
        Debug.Assert(_lines.All(l => l.Quantity > 0), "Every basket line has a positive quantity.");
        Debug.Assert(_lines.All(l => l.UnitPrice >= 0m), "Every basket line has a non-negative unit price.");
    }
}
