using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// What is on a line of a right-to-left block goes from its right to its left, inline-blocks and other
/// boxes placed whole as well as words, and what is too long for the line reaches out at the left (CSS
/// Writing Modes 4 §2.1).
/// </summary>
/// <remarks>
/// <para>
/// A line was laid out from left to right, and only its words were turned round after that. Boxes on it
/// stayed in that order, against the right of the block where they fit and from its left where they did
/// not, and beside a word they changed places with it.
/// </para>
/// <para>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159. The block is 300px wide
/// with <c>direction: rtl</c>, at the left of the page, and the boxes are 10px high inline-blocks.
/// </para>
/// </remarks>
public sealed class LineTextDirectionTests
{
    /// <summary>
    /// The lines this was found with: three boxes that fit were 150..200, 200..250 and 250..300, and
    /// three too wide for the block, on one line, 0..200, 200..400 and 400..600.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "50px", "250..300 200..250 150..200")]
    [InlineData("rtl", "100px", "200..300 100..200 0..100")]
    [InlineData("rtl", "200px", "100..300 -100..100 -300..-100")]
    [InlineData("rtl", "120%", "-60..300 -420..-60 -780..-420")]
    [InlineData("ltr", "50px", "0..50 50..100 100..150")]
    [InlineData("ltr", "200px", "0..200 200..400 400..600")]
    public void Boxes_Follow_One_Another_From_The_Start_Of_The_Text(string direction, string width, string places)
    {
        foreach (string display in (string[])["inline-block", "inline-flex", "inline-grid"])
        {
            Assert.Equal(places, Line($"direction:{direction};white-space:nowrap",
                $"display:{display};width:{width}", $"display:{display};width:{width}", $"display:{display};width:{width}"));
        }
    }

    /// <summary>
    /// Margins, padding and borders keep their sides, and the room they take on the line: 3px left and
    /// 5px right of the first box, and the second is 40px wide between 3px and 7px of padding and border.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "245..295 192..242 162..192 138..168")]
    [InlineData("padding-left:11px;padding-right:7px;border-left-width:2px;border-left-style:solid;border-right-width:3px;border-right-style:solid", "258..308 205..255 175..205 151..181")]
    public void Margins_Padding_And_Borders_Keep_Their_Sides(string style, string places) =>
        Assert.Equal(places, Line(style,
            "width:50px;margin-left:3px;margin-right:5px",
            "width:40px;padding-left:2px;padding-right:4px;border-left-width:1px;border-left-style:solid;border-right-width:3px;border-right-style:solid",
            "width:10%",
            "width:30px;margin-right:-6px"));

    /// <summary>
    /// An alignment moves the line as a whole, and <c>start</c> is the right. A line too long for the
    /// block keeps to its start whatever the alignment (CSS Text 3 §7.1).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "250..300 190..250")]
    [InlineData("end", "60..110 0..60")]
    [InlineData("left", "60..110 0..60")]
    [InlineData("right", "250..300 190..250")]
    [InlineData("center", "155..205 95..155")]
    [InlineData("justify", "250..300 190..250")]
    public void The_Line_Is_Aligned_In_The_Block(string textAlign, string places)
    {
        Assert.Equal(places, Line($"text-align:{textAlign}", "width:50px", "width:60px"));
        Assert.Equal("100..300 -80..100", Line($"text-align:{textAlign};white-space:nowrap", "width:200px", "width:180px"));
    }

    /// <summary>The indent is at the start of the first line, its right.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("20px", "180..280 80..180 200..300")]
    [InlineData("-20px", "220..320 120..220 20..120")]
    [InlineData("10%", "170..270 70..170 200..300")]
    public void The_First_Line_Is_Indented_From_The_Right(string textIndent, string places) =>
        Assert.Equal(places, Line($"text-indent:{textIndent}", "width:100px", "width:100px", "width:100px"));

    /// <summary>Each line starts at the right, and beside a float at the float.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("none", "180..300 80..180 210..300 130..210", "0..10 0..10 16..26 16..26")]
    [InlineData("left", "180..300 80..180 210..300 130..210", "0..10 0..10 16..26 16..26")]
    [InlineData("right", "140..260 40..140 170..260 90..170", "0..10 0..10 16..26 16..26")]
    public void Every_Line_Starts_At_The_Right(string side, string across, string down)
    {
        var (page, block) = Block();
        if (side != "none")
            Add(block, $"float:{side};width:40px;height:30px");
        var boxes = Boxes(block, "width:120px", "width:100px", "width:90px", "width:80px");

        page.Layout();

        Assert.Equal(across, Across(boxes));
        Assert.Equal(down, Down(boxes));
    }

    /// <summary>
    /// A span with a direction of its own runs its way in its place on the line, by the
    /// <c>unicode-bidi</c> the <c>dir</c> attribute brings with it, and so does one in a span. A
    /// <c>direction</c> alone does not reorder what is in an inline box (CSS Writing Modes 4 §2.1).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "direction:ltr;unicode-bidi:embed", "250..300 180..210 210..250 160..180")]
    [InlineData("rtl", "direction:ltr;unicode-bidi:isolate", "250..300 180..210 210..250 160..180")]
    [InlineData("rtl", "direction:ltr;unicode-bidi:bidi-override", "250..300 180..210 210..250 160..180")]
    [InlineData("rtl", "direction:ltr", "250..300 220..250 180..220 160..180")]
    [InlineData("rtl", "", "250..300 220..250 180..220 160..180")]
    [InlineData("ltr", "direction:rtl;unicode-bidi:embed", "0..50 90..120 50..90 120..140")]
    [InlineData("ltr", "direction:rtl;unicode-bidi:isolate", "0..50 90..120 50..90 120..140")]
    [InlineData("ltr", "direction:rtl", "0..50 50..80 80..120 120..140")]
    public void A_Span_Runs_Its_Own_Way_In_Its_Place(string direction, string span, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var first = Boxes(block, "width:50px");
        var inner = Boxes(Add(block, "display:inline;" + span), "width:30px", "width:40px");
        var last = Boxes(block, "width:20px");

        page.Layout();

        Assert.Equal(places, Across([.. first, .. inner, .. last]));
    }

    /// <summary>
    /// A left-to-right span in a right-to-left one in a left-to-right block: each turns what is in it
    /// round, and the innermost runs as the block does.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Spans_Turn_Round_Within_One_Another()
    {
        var (page, block) = Block("direction:ltr");
        var outer = Add(block, "display:inline;direction:rtl;unicode-bidi:isolate");
        var first = Boxes(outer, "width:50px");
        var inner = Boxes(Add(outer, "display:inline;direction:ltr;unicode-bidi:isolate"), "width:30px", "width:40px");
        var last = Boxes(outer, "width:20px");

        page.Layout();

        Assert.Equal("90..140 20..50 50..90 0..20", Across([.. first, .. inner, .. last]));
    }

    /// <summary>
    /// CSS 2.1 §8.6: a span of right-to-left text starts with its right margin, border and padding,
    /// and ends with its left ones, and a box after it is left of all of them.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Span_Has_Its_Edges_On_Their_Sides()
    {
        var (page, block) = Block();
        var first = Boxes(block, "width:50px");
        var inner = Boxes(
            Add(block, "display:inline;margin-left:9px;margin-right:5px;padding-left:2px;padding-right:4px;border-left-width:1px;border-left-style:solid;border-right-width:3px;border-right-style:solid"),
            "width:30px");
        var last = Boxes(block, "width:20px");

        page.Layout();

        Assert.Equal("250..300 208..238 176..196", Across([.. first, .. inner, .. last]));
    }

    /// <summary>
    /// Where a line breaks in a span, the span's right edges are on its first line and its left ones on
    /// its last.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Span_Over_Two_Lines_Has_Its_Right_Edges_On_The_First()
    {
        var (page, block) = Block();
        var inner = Boxes(Add(block, "display:inline;margin-left:9px;margin-right:5px;padding-left:2px;padding-right:4px"), "width:160px", "width:150px");
        var last = Boxes(block, "width:20px");

        page.Layout();

        Assert.Equal("131..291 150..300 119..139", Across([.. inner, .. last]));
        Assert.Equal("0..10 16..26 16..26", Down([.. inner, .. last]));
    }

    /// <summary>
    /// Words and boxes are in one order: a 16px word, a box, another word, each 8px of white space
    /// apart. The box and the first word had changed places.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Words_And_Boxes_Are_In_One_Order()
    {
        var (page, block) = Block();
        var first = AddText(block, "אב ");
        var box = Boxes(block, "width:30px");
        var second = AddText(block, " גדה");

        page.Layout();

        Assert.Equal("284..300", WordsAcross(first));
        Assert.Equal("246..276", Across(box));
        Assert.Equal("214..238", WordsAcross(second));
    }

    /// <summary>
    /// White space after white space takes no room, whichever boxes the two are in (CSS Text 3 §4.1.1):
    /// the words are 8px apart, in the block and in a span after it, and with a positioned box between
    /// them, which is after the first space. They were 16px apart.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Space_After_Another_Takes_No_Room()
    {
        var (page, block) = Block();
        var first = AddText(block, "אב ");
        var second = AddText(Add(block, "display:inline", "span"), " גד ");
        var box = Add(block, "display:inline;position:absolute;width:7px;height:5px", "span");
        var third = AddText(block, " הו");

        page.Layout();

        Assert.Equal("284..300", WordsAcross(first));
        Assert.Equal("260..276", WordsAcross(second));
        Assert.Equal("236..252", WordsAcross(third));
        Assert.Equal("245..252", Across(box));
    }

    /// <summary>
    /// CSS 2.1 §8.6: a span of right-to-left text starts at its right. What it has there is beside its
    /// first word, and what it has at its left beside its last, and that is where the line has to have
    /// room for it: two words of 16px and the 8px between them fit in 54px with 14px on either side, and
    /// not in 53px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("54px", "margin-right:5px;padding-right:9px", "24..40 0..16")]
    [InlineData("53px", "margin-right:5px;padding-right:9px", "23..39 37..53")]
    [InlineData("54px", "margin-left:5px;padding-left:9px", "38..54 14..30")]
    [InlineData("53px", "margin-left:5px;padding-left:9px", "37..53 37..53")]
    [InlineData("54px", "margin-right:5px;padding-left:9px", "33..49 9..25")]
    public void A_Line_Breaks_By_The_Edges_On_It(string width, string style, string places)
    {
        var (page, block) = Block("width:" + width);
        var words = AddText(Add(block, "display:inline;" + style, "span"), "אב גד");

        page.Layout();

        Assert.Equal(places, WordsAcross(words));
    }

    /// <summary>
    /// <c>text-align: justify</c> widens the white space of every line but the last: 90px between
    /// three boxes of 40px, which fill the line with it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Justified_Line_Fills_The_Block_From_The_Right()
    {
        var (page, block) = Block("text-align:justify");
        var boxes = new List<CssBox>();
        foreach (string style in (string[])["width:40px", "width:40px", "width:40px", "width:200px"])
        {
            boxes.AddRange(Boxes(block, style));
            AddText(block, " ");
        }

        page.Layout();

        Assert.Equal("260..300 130..170 0..40 100..300", Across(boxes));
    }

    /// <summary>
    /// A box takes what it holds along to its place: a block in it, one further in, and a positioned one
    /// that is where the text has it. One positioned against the block stays 5px in.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void What_A_Box_Holds_Goes_With_It()
    {
        var (page, block) = Block("position:relative");
        var box = Boxes(block, "width:50px", "width:60px")[1];
        var inner = Add(box, "width:30px;height:4px;direction:ltr");
        var innermost = Add(inner, "width:10px;height:4px");
        var atRest = Add(box, "position:absolute;width:7px;height:2px");
        var outside = Add(box, "position:absolute;left:5px;top:3px;width:7px;height:2px");

        page.Layout();

        Assert.Equal("190..250 220..250 220..230 243..250 5..12", Across(box, inner, innermost, atRest, outside));
    }

    /// <summary>A box shifted by <c>position: relative</c> leaves the others where they are.</summary>
    [Fact(Timeout = 600000)]
    public void A_Relatively_Positioned_Box_Is_Shifted_From_Its_Place() =>
        Assert.Equal("250..300 197..257 150..190", Line("", "width:50px", "width:60px;position:relative;left:7px", "width:40px"));

    /// <summary>
    /// Control, which passes before and after: an inline-block of the other direction, and a block of it
    /// in a right-to-left one, lay their own lines out their own way.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Box_Of_The_Other_Direction_Runs_Its_Own_Way()
    {
        var (page, block) = Block();
        var leftToRight = Boxes(block, "width:100px;direction:ltr")[0];
        var inBox = Boxes(leftToRight, "width:30px", "width:40px");
        var inBlock = Boxes(Add(block, "direction:ltr;width:200px"), "width:30px", "width:40px");

        page.Layout();

        Assert.Equal("200..300 200..230 230..270", Across([leftToRight, .. inBox]));
        Assert.Equal("100..130 130..170", Across(inBlock));
    }

    /// <summary>Laid out again, as a page is when its window changes, everything is where it was.</summary>
    [Fact(Timeout = 600000)]
    public void A_Second_Layout_Changes_Nothing()
    {
        var (page, block) = Block("text-align:center");
        var span = Add(block, "display:inline;direction:ltr;unicode-bidi:embed;padding-left:6px");
        CssBox[] boxes = [.. Boxes(block, "width:50px"), .. Boxes(span, "width:30px", "width:40px"), .. Boxes(block, "width:200px")];

        page.Layout();
        string first = Across(boxes);
        page.Layout();

        Assert.Equal("87..137 143..173 173..213 50..250", first);
        Assert.Equal(first, Across(boxes));
    }

    /// <summary>A 300px wide right-to-left block, or as <paramref name="style"/> says, on a page of its own.</summary>
    private static (LayoutTestPage Page, CssBox Block) Block(string style = "")
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, "width:300px;direction:rtl;" + style));
    }

    private static CssBox[] Boxes(CssBox parent, params string[] styles) =>
        [.. styles.Select(style => Add(parent, "display:inline-block;vertical-align:top;height:10px;" + style))];

    /// <summary>Where inline-blocks of the given styles are in such a block.</summary>
    private static string Line(string blockStyle, params string[] styles)
    {
        var (page, block) = Block(blockStyle);
        var boxes = Boxes(block, styles);

        page.Layout();

        return Across(boxes);
    }
}
