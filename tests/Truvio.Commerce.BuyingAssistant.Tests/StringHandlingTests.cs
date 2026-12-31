using System.Text.Json;
using Truvio.Commerce.BuyingAssistant.Bom;
using Truvio.Commerce.BuyingAssistant.Core;
using Truvio.Commerce.BuyingAssistant.Core.Assistant;
using Truvio.Commerce.BuyingAssistant.Core.Catalog.Dw;
using Truvio.Commerce.BuyingAssistant.Core.Settings;
using Xunit;

namespace Truvio.Commerce.BuyingAssistant.Tests;

public class ProductTextCleanTests
{
    [Fact]
    public void A_less_than_sign_in_plain_text_keeps_its_words()
    {
        Assert.Equal("Fits pipes <20 mm and >10 mm", DwCatalogGateway.Clean("Fits pipes <20 mm and >10 mm", 300));
    }

    [Theory]
    [InlineData("<p>Strong <b>pump</b></p>", "Strong pump")]
    [InlineData("Line one<br/>line two<br />line three", "Line one line two line three")]
    [InlineData("See <a href=\"x\">the manual</a>", "See the manual")]
    [InlineData("Before<!-- c -->after", "Before after")]
    [InlineData("<!DOCTYPE html><P CLASS=\"x\">Text</P>", "Text")]
    [InlineData("<?xml version=\"1.0\"?>Text", "Text")]
    [InlineData("<ul>\r\n  <li>One</li>\r\n  <li>Two</li>\r\n</ul>", "One Two")]
    public void Tags_are_removed(string html, string expected)
    {
        Assert.Equal(expected, DwCatalogGateway.Clean(html, 300));
    }

    [Theory]
    [InlineData("Pressure < 6 bar", "Pressure < 6 bar")]
    [InlineData("<20 mm", "<20 mm")]
    [InlineData("a <= b and c >= d", "a <= b and c >= d")]
    [InlineData("<p>Fits pipes <20 mm and >10 mm</p>", "Fits pipes <20 mm and >10 mm")]
    public void Signs_that_start_no_tag_stay(string text, string expected)
    {
        Assert.Equal(expected, DwCatalogGateway.Clean(text, 300));
    }

    [Fact]
    public void Entities_are_decoded_after_the_tags_are_removed()
    {
        Assert.Equal("Fits pipes <20 mm & up", DwCatalogGateway.Clean("Fits pipes &lt;20 mm &amp; up", 300));
        Assert.Equal("Use <b> for bold", DwCatalogGateway.Clean("Use &lt;b&gt; for bold", 300));
    }

    [Fact]
    public void White_space_is_collapsed_and_empty_values_are_null()
    {
        Assert.Equal("a b c", DwCatalogGateway.Clean("  a \r\n\t b   c ", 300));
        Assert.Null(DwCatalogGateway.Clean(null, 300));
        Assert.Null(DwCatalogGateway.Clean("   ", 300));
    }

    [Fact]
    public void A_long_value_is_cut_with_its_suffix()
    {
        Assert.Equal("abcde...", DwCatalogGateway.Clean("abcdefgh", 5));
        Assert.Equal("abcde", DwCatalogGateway.Clean("abcde", 5));
    }

    [Fact]
    public void A_cut_does_not_split_an_emoji()
    {
        Assert.Equal("ab...", DwCatalogGateway.Clean("ab\uD83D\uDE00cd", 3));
        Assert.Equal("ab\uD83D\uDE00...", DwCatalogGateway.Clean("ab\uD83D\uDE00cd", 4));
    }
}

public class NumberTextTests
{
    [Theory]
    [InlineData("2.5", 2.5)]
    [InlineData("3", 3)]
    [InlineData(" 12 ", 12)]
    [InlineData("-1", -1)]
    [InlineData("+4", 4)]
    [InlineData(".5", 0.5)]
    public void A_number_with_a_decimal_point_is_read(string text, double expected)
    {
        Assert.True(BuyingAssistantEngine.TryParseNumber(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("2,5")]
    [InlineData("1,000")]
    [InlineData("1.234,5")]
    [InlineData("$5")]
    [InlineData("(5)")]
    [InlineData("5 pcs")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_refused_and_reads_as_zero(string? text)
    {
        Assert.False(BuyingAssistantEngine.TryParseNumber(text, out var value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void The_bill_of_materials_quantity_refuses_a_decimal_comma_too()
    {
        Assert.Equal(0, BomToolInput.ParseQuantity(JsonDocument.Parse("\"2,5\"").RootElement));
        Assert.Equal(3, BomToolInput.ParseQuantity(JsonDocument.Parse("\"2.5\"").RootElement));
    }
}

public class StringCutTests
{
    [Fact]
    public void A_text_within_the_limit_is_returned_whole()
    {
        Assert.Equal("abc", StringCut.First("abc", 3));
        Assert.Equal("abc", StringCut.First("abc", 10));
        Assert.Equal("a\uD83D\uDE00", StringCut.First("a\uD83D\uDE00", 3));
    }

    [Fact]
    public void A_longer_text_is_cut_at_the_limit()
    {
        Assert.Equal("abc", StringCut.First("abcdef", 3));
        Assert.Equal("", StringCut.First("abcdef", 0));
    }

    [Fact]
    public void A_cut_inside_an_emoji_drops_the_whole_emoji()
    {
        var text = "ab\uD83D\uDE00cd";
        Assert.Equal("ab", StringCut.First(text, 3));
        Assert.Equal("ab\uD83D\uDE00", StringCut.First(text, 4));
        Assert.Equal("", StringCut.First("\uD83D\uDE00x", 1));
    }

    [Fact]
    public void The_bill_of_materials_prompt_is_not_cut_through_an_emoji()
    {
        var settings = new AssistantSettings { ApiKey = "k", BomEnabled = true, Model = "claude-test", MaxPromptLength = 200 };
        var request = new BomRequest { Prompt = new string('a', 199) + "\uD83D\uDE00 and more", LanguageId = "LANG1", ShopId = "SHOP1", CurrencyCode = "USD", CountryCode = "US" };
        BomModelCall? seen = null;

        BomRunner.Run(request, settings, () => new OneProductCatalog(), c => { seen = c; return new BomModelAnswer(new Dictionary<string, JsonElement>(), 1, 1); }, null);

        Assert.NotNull(seen);
        Assert.Contains(new string('a', 199), seen!.UserMessage);
        Assert.DoesNotContain('\uD83D', seen.UserMessage);
        Assert.DoesNotContain("and more", seen.UserMessage);
    }

    private sealed class OneProductCatalog : IBomCatalog
    {
        public IReadOnlyList<BomCatalogEntry> Load() => new[] { new BomCatalogEntry("P1", "P1", "", "S1", "Shingle", "BDL", "P1 | S1 | Shingle") };

        public BomLine? Price(BomCatalogEntry entry, int quantity, string reason) => null;
    }
}
