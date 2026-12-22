using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Collapsible white space after other collapsible white space takes no room (CSS Text 3 §4.1.1), also where the edge of an
/// element, a float or a positioned box lies between the two, and nor does it at the end of a line (§4.1.3).
/// </summary>
/// <remarks>
/// The flow laid out both of two such spaces: "aa " and " bb" in a <c>&lt;b&gt;</c> stood two spaces apart. And it counted the
/// space at the end of a line where a float or a box that does not wrap was to fit beside the text, so that these went below a
/// line with room for them. A box that shrinks to fit has that room and no more. Every place here is the one Chromium 159 gives
/// the same markup in a font of the same metrics: a character is 8px wide and a line 16px tall.
/// </remarks>
public sealed class CollapsedSpaceTests
{
    /// <summary>
    /// "bb" is a space after "aa", 24px in, whatever the two spaces between them are in and whatever is between those. An
    /// inline-block between them is content, with a space on either side, and a space that is kept takes its room.
    /// </summary>
    [Theory]
    [InlineData("aa <b> bb</b>", 24)]
    [InlineData("<b>aa </b> <i> bb</i>", 24)]
    [InlineData("aa <b> <i> bb</i></b>", 24)]
    [InlineData("aa <b></b> bb", 24)]
    [InlineData("aa <b> </b> bb", 24)]
    [InlineData("aa <i style='position:absolute'>x</i> bb", 24)]
    [InlineData("aa <i style='float:right'>x</i> bb", 24)]
    [InlineData("aa <i style='display:inline-block;width:10px;height:10px'></i> bb", 42)]
    [InlineData("aa <b style='white-space:pre-wrap'> bb</b>", 32)]
    public void Two_Spaces_Take_The_Room_Of_One(string markup, int left)
    {
        var words = Lay("200px", $"<div>{markup}</div>");

        Assert.Equal(left, Word(words, "bb").Left, 1);
        Assert.Equal(Word(words, "aa").Top, Word(words, "bb").Top, 1);
    }

    /// <summary>
    /// A line ends at its last word, so one aligned to the right has "bb" at the side of the block, and "aa" one space before
    /// it, 160px in.
    /// </summary>
    [Fact]
    public void A_Line_With_Collapsed_Spaces_Ends_At_Its_Last_Word()
    {
        var words = Lay("200px", "<div style='text-align:right'>aa <b> bb </b> </div>");

        Assert.Equal(160, Word(words, "aa").Left, 1);
        Assert.Equal(184, Word(words, "bb").Left, 1);
    }

    /// <summary>
    /// A float after "aa bb " goes beside the text where the two fit without the space, in 56px, and below the line in 55px.
    /// </summary>
    [Theory]
    [InlineData("left", 56, 0, 0)]
    [InlineData("left", 55, 0, 16)]
    [InlineData("right", 56, 40, 0)]
    [InlineData("right", 55, 39, 16)]
    public void A_Float_Needs_No_Room_For_The_Space_Before_It(string side, int width, int left, int top)
    {
        var page = new LayoutTestPage(width + "px");
        var block = MarkupBoxes.Add(page.Block, $"<div>aa bb <i style='float:{side}'>xx</i></div>");
        page.Layout();

        var floated = MarkupBoxes.Find(block, "i");
        Assert.Equal(left, floated.Location.X, 1);
        Assert.Equal(top, floated.Location.Y, 1);
    }

    /// <summary>
    /// "aa bb " in a box that does not wrap stays on the line after "xx " where it fits without the space at its end, in 64px,
    /// if the line ends there: nothing follows but white space, a float or a positioned box, or a line break or a block does.
    /// With more on the line it needs the room for the space, too, 72px, since it does not break after that. In less, it goes to
    /// the next line.
    /// </summary>
    [Theory]
    [InlineData("", 64, 63)]
    [InlineData(" <i> </i>", 64, 63)]
    [InlineData("<br/>cc", 64, 63)]
    [InlineData("<div>cc</div>", 64, 63)]
    [InlineData("<i style='float:left'></i>", 64, 63)]
    [InlineData("<i style='position:absolute'>c</i>", 64, 63)]
    [InlineData(" cc", 72, 71)]
    [InlineData(" <i>cc</i>", 72, 71)]
    [InlineData(" <i style='display:inline-block;width:5px;height:5px'></i>", 72, 71)]
    public void A_Box_That_Does_Not_Wrap_Needs_Room_For_The_Space_At_Its_End_Only_If_More_Follows(string after, int fits, int doesNot)
    {
        AssertPlaces(fits, 24, 0);
        AssertPlaces(doesNot, 0, 16);

        void AssertPlaces(int width, int left, int top)
        {
            var words = Lay(width + "px", $"<div>xx <b style='white-space:nowrap'>aa bb </b>{after}</div>");

            Assert.Equal(left, Word(words, "aa").Left, 1);
            Assert.Equal(top, Word(words, "aa").Top, 1);
            Assert.Equal(top, Word(words, "bb").Top, 1);
        }
    }

    /// <summary>
    /// A box that does not wrap and starts with a space needs room for that too, where the line can break before the box: "aaa bb"
    /// is 48px wide, and in 47px "bb" goes to the next line rather than past the edge of the block. After a space the one at the
    /// start of the box takes no room, and "aaa bb" is as wide.
    /// </summary>
    [Theory]
    [InlineData("aaa<wbr/><b style='white-space:nowrap'> bb </b>")]
    [InlineData("aaa<wbr/><b style='white-space:nowrap'> bb</b>")]
    [InlineData("<i style='display:inline-block'>aaa</i><b style='white-space:nowrap'> bb </b>")]
    [InlineData("aaa <b style='white-space:nowrap'> bb </b>")]
    public void A_Box_That_Does_Not_Wrap_Needs_Room_For_The_Space_At_Its_Start(string markup)
    {
        var fits = Lay("48px", $"<div>{markup}</div>");
        Assert.Equal(32, Word(fits, "bb").Left, 1);
        Assert.Equal(0, Word(fits, "bb").Top, 1);

        var doesNot = Lay("47px", $"<div>{markup}</div>");
        Assert.Equal(0, Word(doesNot, "bb").Left, 1);
        Assert.Equal(16, Word(doesNot, "bb").Top, 1);
    }

    /// <summary>
    /// What closes after the last word of a box that does not wrap needs room where the line ends there, though the space after
    /// the word needs none: the right padding, border and margin of the box and of the boxes that end with it, and an empty box in
    /// it. "foo" and "bar" are on one line of a block <paramref name="width"/> wide, and on two of one that is a pixel narrower.
    /// </summary>
    [Theory]
    [InlineData("foo <b style='white-space:nowrap;padding-right:4px'>bar </b>", 60)]
    [InlineData("foo <b style='white-space:nowrap;border-right-style:solid;border-right-width:2px'>bar </b>", 58)]
    [InlineData("foo <b style='white-space:nowrap;margin-right:-4px'>bar </b>", 52)]
    [InlineData("foo <i style='padding-right:4px'><b style='white-space:nowrap'>bar </b></i><br/>cc", 60)]
    [InlineData("foo <b style='white-space:nowrap'>bar <i style='padding-right:4px'></i></b>", 60)]
    [InlineData("foo <b style='white-space:nowrap'>bar </b><i style='padding-right:4px'></i>", 56)]
    [InlineData("foo <b style='white-space:nowrap'>bar </b><wbr/>", 56)]
    public void What_Closes_After_A_Box_That_Does_Not_Wrap_Needs_Room(string markup, int width)
    {
        Assert.Equal(0, Word(Lay($"{width}px", $"<div>{markup}</div>"), "bar").Top, 1);
        Assert.Equal(16, Word(Lay($"{width - 1}px", $"<div>{markup}</div>"), "bar").Top, 1);
    }

    private static CssRect[] Lay(string width, string markup)
    {
        var page = new LayoutTestPage(width);
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return MarkupBoxes.WordsIn(page.Block).ToArray();
    }

    private static CssRect Word(IEnumerable<CssRect> words, string text) => words.Single(word => word.Text == text);
}
