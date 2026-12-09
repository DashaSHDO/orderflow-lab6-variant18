using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class BasketTests
{
    [Fact]
    public void Adding_a_null_product_names_the_invalid_argument()
    {
        var basket = new Basket();

        Action act = () => basket.Add(null!, 1);

        act.Should().Throw<ArgumentNullException>().WithParameterName("product");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Adding_a_non_positive_quantity_is_rejected(int quantity)
    {
        var basket = new Basket();
        var product = new Product { Id = 1, Name = "Stapler", Price = 12.90m };

        Action act = () => basket.Add(product, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
        basket.Lines.Should().BeEmpty();
    }

    [Fact]
    public void Adding_a_product_without_a_positive_identifier_is_rejected()
    {
        var basket = new Basket();

        Action act = () => basket.Add(new Product { Id = 0, Name = "Stapler", Price = 12.90m }, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Adding_a_product_with_a_negative_price_is_rejected()
    {
        var basket = new Basket();

        Action act = () => basket.Add(new Product { Id = 1, Name = "Stapler", Price = -1m }, 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Adding_the_same_product_twice_keeps_one_line_and_adds_its_quantity()
    {
        var basket = new Basket();
        var product = new Product { Id = 1, Name = "Stapler", Price = 12.90m };

        basket.Add(product, 2);
        basket.Add(product, 3);

        basket.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
        basket.ItemCount.Should().Be(5);
        basket.Subtotal.Should().Be(64.50m);
    }

    [Fact]
    public void Changing_quantity_sets_the_item_count_and_subtotal()
    {
        var basket = new Basket();
        basket.Add(new Product { Id = 1, Name = "Stapler", Price = 12.90m }, 2);

        basket.ChangeQuantity(1, 4);

        basket.ItemCount.Should().Be(4);
        basket.Subtotal.Should().Be(51.60m);
    }

    [Fact]
    public void Removing_a_product_removes_its_line_and_totals()
    {
        var basket = new Basket();
        basket.Add(new Product { Id = 1, Name = "Stapler", Price = 12.90m }, 2);

        basket.Remove(1);

        basket.Lines.Should().BeEmpty();
        basket.ItemCount.Should().Be(0);
        basket.Subtotal.Should().Be(0m);
    }

    [Fact]
    public void Removing_a_product_that_is_absent_is_a_no_op()
    {
        var basket = new Basket();

        basket.Remove(1);

        basket.Lines.Should().BeEmpty();
    }

    [Fact]
    public void Changing_zero_quantity_is_rejected_without_removing_the_line()
    {
        var basket = new Basket();
        basket.Add(new Product { Id = 1, Name = "Stapler", Price = 12.90m }, 2);

        Action act = () => basket.ChangeQuantity(1, 0);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
        basket.Lines.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public void Changing_quantity_on_an_absent_product_is_rejected()
    {
        var basket = new Basket();

        Action act = () => basket.ChangeQuantity(1, 2);

        act.Should().Throw<InvalidOperationException>().WithMessage("*not in the basket*");
    }
}
