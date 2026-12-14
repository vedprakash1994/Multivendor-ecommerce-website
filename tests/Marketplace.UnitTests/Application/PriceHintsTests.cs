using Marketplace.Application.Ai;

namespace Marketplace.UnitTests.Application;

public sealed class PriceHintsTests
{
    [Theory]
    [InlineData("cheapest coffee under 20", null, "20")]
    [InlineData("gift below ₹2000", null, "2000")]
    [InlineData("mugs under 2k", null, "2000")]
    [InlineData("something less than Rs. 1,500", null, "1500")]
    [InlineData("bowls up to 49.50", null, "49.50")]
    [InlineData("jewellery over 300", "300", null)]
    [InlineData("prints at least $25", "25", null)]
    [InlineData("vases between 500 and 1500", "500", "1500")]
    [InlineData("vases between 1500 to 500", "500", "1500")]
    [InlineData("handmade mugs", null, null)]
    [InlineData("2 mugs for my parents", null, null)]   // a number that is not a price limit
    [InlineData("toys under 2 kids can share", null, "2")] // "k" of "kids" is not "thousand"
    public void Reads_price_limits_from_plain_words(string text, string? min, string? max)
    {
        var range = PriceHints.Parse(text);

        Assert.Equal(min is null ? null : decimal.Parse(min, System.Globalization.CultureInfo.InvariantCulture), range.Min);
        Assert.Equal(max is null ? null : decimal.Parse(max, System.Globalization.CultureInfo.InvariantCulture), range.Max);
    }

    [Fact]
    public void Finds_every_amount_in_the_text()
    {
        var amounts = PriceHints.AmountsIn("between 500 and 1.5k, not 20");
        Assert.Equal(new decimal[] { 20, 500, 1500 }, amounts.Order());
    }
}
