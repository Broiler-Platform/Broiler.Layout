using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The tag of a box tells names apart as the DOM does: they are the same in any ASCII case and in no other.
/// </summary>
/// <remarks>
/// It compared the names of attributes without regard to the case of any letter, so <c>é</c> took the place of
/// <c>É</c>. A map that tells more names apart than the tag made its constructor throw, and the page was not laid
/// out.
/// </remarks>
public sealed class HtmlTagTests
{
    [Theory]
    [InlineData("href", "HREF")]
    [InlineData("viewbox", "viewBox")]
    [InlineData("data-é", "DATA-é")]
    public void An_Attribute_Is_Found_In_Any_ASCII_Case(string name, string other)
    {
        var tag = new HtmlTag("a", isSingle: false);

        tag.SetAttribute(name, "first");
        tag.SetAttribute(other, "second");

        Assert.Equal("second", tag.TryGetAttribute(name));
        Assert.Equal("second", Assert.Single(tag.Attributes).Value);
    }

    [Theory]
    [InlineData("\u00C9", "\u00E9")]
    [InlineData("a\u0345", "a\u03B9")]
    [InlineData("onclick", "onclic\u212A")] // a kelvin sign, whose lower case is a k
    [InlineData("href", "hr\u00ADef")] // a soft hyphen
    public void Names_That_Differ_In_Anything_Else_Are_Two_Attributes(string first, string second)
    {
        var tag = new HtmlTag("a", isSingle: false);

        tag.SetAttribute(first, "first");
        tag.SetAttribute(second, "second");

        Assert.Equal("first", tag.TryGetAttribute(first));
        Assert.Equal("second", tag.TryGetAttribute(second));
    }

    [Fact]
    public void A_Map_That_Tells_More_Names_Apart_Is_No_Error()
    {
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HREF"] = "first", ["href"] = "second", ["\u00C9"] = "third", ["\u00E9"] = "fourth",
        };

        var tag = new HtmlTag("a", isSingle: false, attributes);

        Assert.Equal("second", tag.TryGetAttribute("href"));
        Assert.Equal("third", tag.TryGetAttribute("\u00C9"));
        Assert.Equal("fourth", tag.TryGetAttribute("\u00E9"));
    }

    [Theory]
    [InlineData("br", true)]
    [InlineData("BR", true)]
    [InlineData("b\u00ADr", false)] // a soft hyphen
    public void Only_A_Br_Is_A_Line_Break(string name, bool isBreak)
    {
        var box = new CssBox(null, new HtmlTag(name, isSingle: true), new Uri("about:blank"));

        Assert.Equal(isBreak, box.IsBrElement);
    }
}
