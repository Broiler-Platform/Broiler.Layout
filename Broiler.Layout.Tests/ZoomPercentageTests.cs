using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// With native zoom, a percentage is one of the size it refers to as that is on the page. The <c>zoom</c> of the box itself has no
/// part in it, and that of all that is around the box is in that size already.
/// </summary>
/// <remarks>
/// <para>
/// Block layout multiplied a percentage by the box's own zoom: in a container 200px wide on the page, a box with
/// <c>zoom: 2; width: 50%</c> was 200px wide, where browsers make it 100px wide. So were its height, its limits, its margins, its
/// padding and its insets, and the percentage in a calculation. On a line, in a table and of a replaced box they were right.
/// </para>
/// <para>
/// Where nothing else is said, the container is 100 × 100px in a block with <c>zoom: 2</c>, so 200 × 200px on the page. The box in it
/// has a <c>zoom: 2</c> of its own and is 10 × 10px, so 40 × 40px. Each page is laid out twice, to the same boxes. They are Chromium
/// 159's, with the same markup.
/// </para>
/// </remarks>
public sealed class ZoomPercentageTests
{
    private const string Row = "display:flex;";
    private const string Column = "display:flex;flex-direction:column;";
    private const string Grid = "display:grid;";

    private static readonly Uri BaseUrl = new("file:///zoom-percentage.html");

    /// <summary>Wherever a box is, each of its percentages is one of its container.</summary>
    [Theory]
    [MemberData(nameof(PlacesAndStyles))]
    public void A_Percentage_Is_One_Of_The_Container(string place, string style)
    {
        var (container, own) = Places[place];

        AssertPlace(Styles[style], InContainer(container, own + style));
    }

    public static TheoryData<string, string> PlacesAndStyles
    {
        get
        {
            var data = new TheoryData<string, string>();

            foreach (string place in Places.Keys)
            {
                foreach (string style in Styles.Keys)
                {
                    if (place != "positioned" || !style.StartsWith("position:"))
                        data.Add(place, style);
                }
            }

            return data;
        }
    }

    private static readonly Dictionary<string, (string Container, string Style)> Places = new()
    {
        ["a block"] = ("overflow:hidden", ""), // which keeps the margins of the box in the container
        ["a float"] = ("", "float:left;"),
        ["on a line"] = ("font-size:0;line-height:0", "display:inline-block;vertical-align:top;"),
        ["positioned"] = ("position:relative", "position:absolute;"),
        ["in a row"] = (Row, ""),
        ["in a column"] = (Column, ""),
        ["in a grid"] = (Grid, ""),
    };

    private static readonly Dictionary<string, string> Styles = new()
    {
        ["width:50%"] = "0,0 100x40",
        ["width:calc(50% + 10px)"] = "0,0 140x40",
        ["width:min(50%,30px)"] = "0,0 100x40", // 100, not the 30 × 4
        ["width:max(20%,5px)"] = "0,0 40x40",   // 40, not the 5 × 4
        ["width:90%;max-width:50%"] = "0,0 100x40",
        ["width:90%;max-width:calc(50% + 10px)"] = "0,0 140x40",
        ["min-width:50%"] = "0,0 100x40",
        ["height:50%"] = "0,0 40x100",
        ["height:calc(50% + 10px)"] = "0,0 40x140",
        ["height:90%;max-height:50%"] = "0,0 40x100",
        ["min-height:50%"] = "0,0 40x100",
        ["margin-left:10%;margin-top:20%"] = "20,40 40x40",
        ["margin-left:calc(10% + 5px)"] = "40,0 40x40",
        ["padding-left:10%"] = "0,0 60x40",
        ["padding-left:20%;padding-top:calc(10% + 5px)"] = "0,0 80x80",
        ["width:50%;padding-left:10%;box-sizing:border-box"] = "0,0 100x40",
        ["position:relative;left:10%;top:20%"] = "20,40 40x40",
        ["position:relative;right:10%;bottom:20%"] = "-20,-40 40x40",
        ["position:relative;left:calc(10% + 5px)"] = "40,0 40x40",
    };

    /// <summary>
    /// The insets of a positioned box are percentages of the box it is positioned against, and so is what is between them, which
    /// gives the box its size, or its <c>auto</c> margins their share.
    /// </summary>
    [Theory]
    [InlineData("left:10%;top:20%", "20,40 40x40")]
    [InlineData("right:10%;bottom:20%", "140,120 40x40")]
    [InlineData("left:calc(10% + 5px);top:calc(20% - 5px)", "40,20 40x40")]
    [InlineData("left:10%;right:20%;top:0;width:auto", "20,0 140x40")]
    [InlineData("top:10%;bottom:20%;left:0;height:auto", "0,20 40x140")]
    [InlineData("left:10%;right:30%;top:0;margin-left:auto;margin-right:auto", "60,0 40x40")]
    [InlineData("left:10%;right:30%;top:0;margin-left:auto", "100,0 40x40")]
    [InlineData("top:10%;bottom:30%;left:0;margin-top:auto;margin-bottom:auto", "0,60 40x40")]
    [InlineData("top:10%;bottom:30%;left:0;margin-top:auto;margin-bottom:auto;height:fit-content;padding-top:10px", "0,60 40x40")]
    [InlineData("left:10%;right:30%;top:0;justify-self:center", "60,0 40x40")]
    [InlineData("left:10%;right:30%;top:0;justify-self:end;width:auto;padding-left:10px", "100,0 40x40")]
    [InlineData("top:10%;bottom:30%;left:0;align-self:center", "0,60 40x40")]
    [InlineData("top:10%;bottom:30%;left:0;align-self:end", "0,100 40x40")]
    [InlineData("left:10%;right:30%;top:0;width:stretch", "20,0 120x40")]
    public void An_Inset_Is_One_Of_What_The_Box_Is_Positioned_Against(string style, string expected)
    {
        foreach (string container in new[] { "", Row, Column, Grid })
            AssertPlace(expected, InContainer(container + "position:relative", "position:absolute;" + style));
    }

    /// <summary>
    /// What is in a positioned box between its insets goes by the height that they leave it, before the box has that.
    /// </summary>
    [Theory]
    [InlineData("height:50%")]
    [InlineData("position:absolute;width:100%;height:50%")]
    public void A_Percentage_Refers_To_The_Height_Between_Insets(string style) =>
        AssertPlace("0,20 40x70", InContainer("position:relative",
            "position:absolute;top:10%;bottom:20%;height:auto", content: $"<div id='b' style='{style}'></div>", id: ""));

    /// <summary>
    /// A positioned box as wide as its content has the room for it that its insets leave, here 80px, which is for two of the five boxes
    /// in it on each line.
    /// </summary>
    [Theory]
    [InlineData("left:60%", "120,0 80x60")]
    [InlineData("right:60%", "0,0 80x60")]
    [InlineData("left:10%;right:50%;justify-self:center", "20,0 80x60")]
    [InlineData("left:10%;right:50%;width:fit-content", "20,0 80x60")]
    public void The_Room_For_The_Content_Is_Between_The_Insets(string style, string expected) =>
        AssertPlace(expected, InContainer("position:relative;font-size:0;line-height:0", "position:absolute;top:0;width:auto;height:auto;" + style,
            content: string.Concat(Enumerable.Repeat("<div style='display:inline-block;vertical-align:top;width:10px;height:5px'></div>", 5))));

    /// <summary>
    /// The window is as large as it is, whatever zoom there is around a box in it, and a percentage of a fixed box, or of one that is
    /// not positioned against any other, is one of that.
    /// </summary>
    [Theory]
    [InlineData("left:25%;top:25%", "256,192 40x40")]
    [InlineData("right:25%;bottom:25%", "728,536 40x40")]
    [InlineData("left:0;top:0;width:50%;height:calc(50% + 10px)", "0,0 512x424")]
    [InlineData("left:25%;right:25%;top:25%;bottom:25%;width:auto;height:auto", "256,192 512x384")]
    [InlineData("left:0;top:0;margin-left:25%;padding-top:25%", "256,0 40x296")]
    public void A_Percentage_Of_The_Window_Has_No_Zoom(string style, string expected)
    {
        AssertPlace(expected, InContainer("", "position:fixed;" + style));
        AssertPlace(expected, InContainer("", "position:absolute;" + style));
    }

    /// <summary>A width that comes of a height and the ratio of the box goes by that height as it is.</summary>
    [Theory]
    [InlineData("a block")]
    [InlineData("a float")]
    [InlineData("positioned")]
    [InlineData("in a row")]
    public void A_Width_By_The_Ratio_Goes_By_The_Percentage_Of_The_Height(string place) =>
        AssertPlace("0,0 50x100", InContainer(Places[place].Container, Places[place].Style + "width:auto;height:50%;aspect-ratio:1/2"));

    /// <summary>
    /// Columns are as tall as the percentage makes them, 100px, so each has two of the boxes in it, which are 50px tall, and the third is
    /// at the top of the second column. Layout has the height of the container before that of the columns only where it is a percentage
    /// itself.
    /// </summary>
    [Theory]
    [InlineData("height:50%", 4)]
    [InlineData("max-height:50%", 6)]
    public void Columns_Are_As_Tall_As_The_Percentage_Of_The_Container(string style, int boxes) =>
        AssertPlace("100,0 100x50", "<div style='zoom:2;height:100px'><div id='c' style='width:100px;height:100%;overflow:hidden'>"
            + $"<div style='zoom:2;column-count:2;column-gap:0;width:50px;{style}'>"
            + string.Concat(Enumerable.Range(1, boxes).Select(i => $"<div id='{(i == 3 ? "b" : i)}' style='height:12.5px'></div>"))
            + "</div></div></div>");

    /// <summary>
    /// The zoom around the box is in a percentage, and that of the box in a length alone, whatever the two come to together: they can
    /// come to 1, and the percentage was doubled all the same.
    /// </summary>
    [Theory]
    [InlineData("1", "2", "10,0 75x40")]        // 50 + 20 + 5 of 100px, and (10% of 100) + 15 × 2
    [InlineData("0.5", "2", "5,0 37.5x20")]     // half of all that is one of the container, and 5 + 15 × 1
    [InlineData("2", "0.5", "20,0 120x35")]
    [InlineData("2", "150%", "20,0 140x65")]
    [InlineData("3", "3", "30,0 255x165")]
    public void Only_The_Zoom_Around_A_Box_Is_In_Its_Percentages(string around, string own, string expected) =>
        AssertPlace(expected, $"<div style='zoom:{around}'><div id='c' style='width:100px;height:100px;overflow:hidden'>"
            + $"<div id='b' style='zoom:{own};margin-left:10%;width:calc(50% + 10px);padding-left:5%;height:calc(10% + 15px)'></div></div></div>");

    /// <summary>Boxes in each other that all have a zoom and percentages are each a part of the one around.</summary>
    [Fact]
    public void Percentages_In_Each_Other_Are_Each_One_Of_The_Box_Around()
    {
        const string Half = "zoom:2;width:50%;height:50%;margin-left:10%";

        AssertPlace("35,0 25x25", InContainer("overflow:hidden", "overflow:hidden;" + Half["zoom:2;".Length..],
            content: $"<div style='{Half};overflow:hidden'><div id='b' style='{Half}'></div></div>", id: ""));
    }

    /// <summary>
    /// A <c>stretch</c> size is a percentage of the container to layout, less the margins. The box was twice as wide or as tall as
    /// what it is to fill.
    /// </summary>
    [Theory]
    [InlineData("width:stretch", "0,0 200x40")]
    [InlineData("width:-webkit-fill-available;margin-left:10%;margin-right:5px", "20,0 160x40")]
    [InlineData("width:stretch;padding-left:10%", "0,0 200x40")]
    [InlineData("height:stretch", "0,0 40x200")]
    [InlineData("min-height:stretch", "0,0 40x200")]
    public void A_Box_Stretches_To_Its_Container(string style, string expected)
    {
        foreach (string container in new[] { "overflow:hidden", Row, Column, Grid })
            AssertPlace(expected, InContainer(container, style));
    }

    /// <summary>It is the same as a limit, but for a grid item, which browsers do not hold to it.</summary>
    [Theory]
    [InlineData("overflow:hidden", "0,0 200x40")]
    [InlineData(Row, "0,0 200x40")]
    [InlineData(Column, "0,0 200x40")]
    [InlineData(Grid, "0,0 360x40")]
    public void A_Box_Is_Held_To_What_It_Would_Stretch_To(string container, string expected) =>
        AssertPlace(expected, InContainer(container, "width:90px;max-width:stretch"));

    /// <summary>
    /// A percentage of an item in a grid is one of its area, here 60 × 140px on the page, 140px from the left and 60px from the top.
    /// </summary>
    [Theory]
    [InlineData("width:50%;height:50%", "140,60 30x70")]
    [InlineData("width:90%;max-width:50%", "140,60 30x40")]
    [InlineData("margin-left:10%;padding-left:20%;width:5px", "146,60 32x40")]
    [InlineData("position:relative;left:10%", "146,60 40x40")]
    [InlineData("position:absolute;left:10%;top:10%;width:50%", "146,74 30x40")]
    [InlineData("width:auto;height:50%", "140,60 60x70")]
    public void A_Percentage_In_A_Grid_Is_One_Of_The_Area(string style, string expected) =>
        AssertPlace(expected, InContainer("position:relative;display:grid;grid-template-columns:70px 30px;grid-template-rows:30px 70px",
            "grid-column:2 / 3;grid-row:2 / 3;" + style));

    /// <summary>
    /// A flex item is no less wide and no wider than the percentages in its limits make it, as its row flexes it and as it is laid out
    /// after that.
    /// </summary>
    [Theory]
    [InlineData(Row, "flex-grow:1;max-width:50%", "0,0 100x40")]
    [InlineData(Row, "flex-grow:1;max-width:calc(50% + 10px);margin-left:10%", "20,0 140x40")]
    [InlineData(Row, "flex:0 1 5px;min-width:50%", "0,0 100x40")]
    [InlineData(Row, "flex:0 0 50%;padding-left:10%", "0,0 120x40")]
    [InlineData(Row, "height:auto;margin-top:10%;margin-bottom:20%", "0,20 40x140")]
    [InlineData(Column, "flex-grow:1;max-height:50%", "0,0 40x100")]
    [InlineData(Column, "flex:0 1 5px;min-height:50%;margin-top:10%", "0,20 40x100")]
    [InlineData(Column, "width:auto;margin-left:10%;margin-right:20%", "20,0 140x40")]
    public void The_Limits_And_Margins_Of_A_Flex_Item_Are_Percentages_Of_Its_Container(string container, string style, string expected) =>
        AssertPlace(expected, InContainer(container, style));

    /// <summary>
    /// A box as wide as its content is one of nothing while that is measured, and then of the box around it. Layout goes by the zoom of
    /// the box for its lengths alone.
    /// </summary>
    [Theory]
    [InlineData("float:left", "width:20px;margin-left:10%", "8,0 80x40")]
    [InlineData("display:inline-block;vertical-align:top", "width:20px;padding-left:25%", "0,0 100x40")]
    [InlineData("position:absolute", "width:20px;max-width:50%", "0,0 40x40")]
    public void A_Percentage_In_A_Box_As_Wide_As_Its_Content_Is_One_Of_That(string box, string style, string expected) =>
        AssertPlace(expected, $"<div style='zoom:2;width:200px;position:relative;font-size:0;line-height:0'><div id='c' style='{box}'>"
            + $"<div id='b' style='zoom:2;height:10px;{style}'></div></div></div>");

    /// <summary>A rule is sized like a block.</summary>
    [Theory]
    [InlineData("width:50%", "0,20 100x40")]
    [InlineData("width:calc(50% + 10px)", "0,20 140x40")]
    [InlineData("max-width:50%", "0,20 100x40")]
    [InlineData("width:10%;min-width:50%;margin-left:10%", "20,20 100x40")]
    public void A_Percentage_Of_A_Rule_Is_One_Of_The_Container(string style, string expected)
    {
        var page = new LayoutTestPage("1000px", scalesFont: true);
        var container = MarkupBoxes.Add(page.Block, InContainer("overflow:hidden")).Boxes[0];
        var rule = new CssBoxHr(container, new HtmlTag("hr", true, null), BaseUrl) { Display = CssConstants.Block };
        Style(rule, "zoom:2;margin:5px 0;border:0;height:10px;" + style);

        AssertPlaceTwice(expected, page, container, rule);
    }

    /// <summary>
    /// The sizes of an image and a canvas were right. Their margins, padding and insets are resolved like those of any box, and were
    /// not.
    /// </summary>
    [Theory]
    [InlineData("width:50%", "0,0 100x50")]
    [InlineData("margin-left:10%;margin-top:20%", "20,40 80x40")]
    [InlineData("padding-left:10%;padding-bottom:calc(10% + 5px)", "0,0 100x80")]
    [InlineData("position:relative;left:10%;top:20%", "20,40 80x40")]
    [InlineData("position:absolute;left:10%;top:20%", "20,40 80x40")]
    [InlineData("float:left;margin-left:10%", "20,0 80x40")]
    public void The_Edges_Of_A_Replaced_Box_Are_Percentages_Of_The_Container(string style, string expected)
    {
        foreach (string container in new[] { "", "align-items:flex-start;" + Row, "justify-items:start;align-items:start;" + Grid })
        {
            AssertPlace(expected, InContainer(container + "position:relative;font-size:0;line-height:0",
                content: $"<canvas id='b' width='20' height='10' style='zoom:2;vertical-align:top;{style}'></canvas>"));
        }

        AssertPlace(expected, InContainer("position:relative;font-size:0;line-height:0",
            content: $"<img id='b' src='20x10' style='zoom:2;vertical-align:top;{style}'/>"));
    }

    /// <summary>A canvas as an item of a grid is sized by itself, and its other side comes of the ratio.</summary>
    [Theory]
    [InlineData("height:50%", "0,0 200x100")]
    [InlineData("height:calc(20% + 5px)", "0,0 120x60")]
    [InlineData("width:50%", "0,0 100x50")]
    public void A_Canvas_In_A_Grid_Is_One_Of_Its_Area(string style, string expected) =>
        AssertPlace(expected, InContainer(Grid, content: $"<canvas id='b' width='20' height='10' style='zoom:2;{style}'></canvas>"));

    /// <summary>The margins, limits and insets of a table and the edges of what is in a cell are percentages like any.</summary>
    [Theory]
    [InlineData("width:50%;margin-left:10%", "20,0 100x40")]
    [InlineData("min-width:50%", "0,0 100x40")]
    [InlineData("position:relative;left:10%;top:20%", "20,40 40x40")]
    [InlineData("position:absolute;left:10%;top:20%", "20,40 40x40")]
    [InlineData("position:absolute;left:10%;right:30%;top:0;margin-left:auto;margin-right:auto", "60,0 40x40")]
    public void A_Table_Goes_By_The_Container(string style, string expected) =>
        AssertPlace(expected, InContainer("overflow:hidden;position:relative", "display:table;border-spacing:0;" + style));

    [Theory]
    [InlineData("width:50%", "0,0 100x40")]
    [InlineData("width:10px;margin-left:10%;padding-left:20%", "20,0 80x40")]
    public void What_Is_In_A_Cell_Goes_By_The_Cell(string style, string expected) =>
        AssertPlace(expected, "<div style='zoom:2'><div style='display:table;border-spacing:0;table-layout:fixed;width:100px'><div style='display:table-row'>"
            + $"<div id='c' style='display:table-cell;padding:0'><div id='b' style='zoom:2;height:10px;{style}'></div></div></div></div></div>");

    /// <summary>
    /// A box with vertical text is laid out on its side, and turned after that. A percentage is one of the same side of the container
    /// as in any other box, and so it is in a container with vertical text.
    /// </summary>
    [Theory]
    [InlineData("", "writing-mode:vertical-rl;width:50%;height:calc(20% + 10px)", "0,0 100x80")]
    [InlineData("", "writing-mode:vertical-lr;margin-left:10%;max-height:15%", "20,0 40x30")]
    [InlineData("", "writing-mode:vertical-lr;min-width:50%;min-height:30%", "0,0 100x60")]
    [InlineData("writing-mode:vertical-lr", "width:50%;height:calc(20% + 10px)", "0,0 100x80")]
    [InlineData("writing-mode:vertical-lr", "min-width:50%;max-height:15%", "0,0 100x30")]
    [InlineData("writing-mode:vertical-lr", "position:absolute;left:10%;top:20%;width:25%", "20,40 50x40")]
    [InlineData("writing-mode:vertical-rl", "position:absolute;right:10%;bottom:20%;height:25%", "140,110 40x50")]
    [InlineData("writing-mode:vertical-lr", "position:absolute;left:0;top:10%;bottom:30%;justify-self:center", "0,60 40x40")]
    [InlineData("writing-mode:vertical-lr", "position:absolute;top:0;left:10%;right:30%;align-self:center", "60,0 40x40")]
    public void With_Vertical_Text_A_Percentage_Is_One_Of_The_Same_Side(string container, string style, string expected) =>
        AssertPlace(expected, InContainer("overflow:hidden;position:relative;" + container, style));

    /// <summary>
    /// A box sticks a percentage of what is scrolled from its edges. Here that is 200px high on the page, and the box, 60px below its
    /// top, has 10% of it, 20px, or half of it, 100px.
    /// </summary>
    [Theory]
    [InlineData("top:10%", "0,60 40x40")]
    [InlineData("top:50%", "0,100 40x40")]
    [InlineData("top:calc(50% + 5px)", "0,120 40x40")]
    public void A_Box_Sticks_A_Percentage_From_The_Edge(string style, string expected) =>
        AssertPlace(expected, InContainer("overflow:hidden", content: "<div style='height:30px'></div>"
            + $"<div id='b' style='zoom:2;width:10px;height:10px;position:sticky;{style}'></div><div style='height:200px'></div>"));

    /// <summary>
    /// What an anchor places has its other insets, its margins and its sizes in percentages of the box it is positioned against, or of
    /// its area by the anchor. The anchor here is 60 × 20px on the page, 40px from the left and the top.
    /// </summary>
    [Theory]
    [InlineData("top:anchor(bottom);left:10%", "20,60 40x40")]
    [InlineData("top:calc(anchor(bottom) + 10%);left:anchor(left)", "40,80 40x40")]
    [InlineData("top:anchor(bottom);left:anchor(right);margin-left:10%;margin-top:5%", "120,70 40x40")]
    [InlineData("top:anchor(bottom);left:anchor(right);width:25%;height:20%", "100,60 50x40")]
    [InlineData("position-area:bottom right;top:10%;left:10%", "110,74 40x40")]
    [InlineData("position-area:bottom span-left;top:10%;right:10%", "50,74 40x40")]
    [InlineData("left:anchor(right);top:190px;position-try-fallbacks:--other", "40,40 40x40")]
    public void An_Anchored_Box_Goes_By_What_It_Is_Positioned_Against(string style, string expected) =>
        AssertPlace(expected, InContainer("position:relative",
            content: "<div style='position:absolute;left:20px;top:20px;width:30px;height:10px;anchor-name:--a'></div>"
                + $"<div id='b' style='zoom:2;position:absolute;position-anchor:--a;width:10px;height:10px;{style}'><div></div></div>"),
            rules: "@position-try --other { top: 20%; left: 10%; margin-left: 10% }");

    /// <summary>
    /// A document in a frame has the size of the frame, 200 × 100px here, and a box that is fixed in it or not positioned against any
    /// other goes by that.
    /// </summary>
    [Theory]
    [InlineData("width:50%;height:50%;margin-left:10%", "20,0 100x50")]
    [InlineData("position:fixed;left:10%;top:20%;width:50%;height:50%", "20,20 100x50")]
    [InlineData("position:absolute;right:10%;bottom:20%;width:50%;height:50%", "80,30 100x50")]
    public void What_Is_In_A_Frame_Goes_By_The_Frame(string style, string expected)
    {
        var page = new LayoutTestPage("1000px", scalesFont: true);
        var frame = new CssBox(Styled(page.Block, "zoom:2"), new HtmlTag("iframe", false, null), BaseUrl);
        Style(frame, "display:block;width:100px;height:50px");
        var document = new CssBox(frame, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.None,
            IsNestedBrowsingContextRoot = true,
        };

        AssertPlaceTwice(expected, page, frame, Styled(document, "zoom:2;" + style));
    }

    /// <summary>Without native zoom, which is the default, <c>zoom</c> has no part in a percentage, nor in a length.</summary>
    [Theory]
    [InlineData("width:calc(50% + 10px);height:50%;margin-left:10%;padding-left:10%", "10,0 70x50")]
    [InlineData("position:absolute;left:10%;top:calc(20% + 5px);max-width:5%;min-height:30%", "10,25 5x30")]
    [InlineData("position:relative;left:10%;top:10%;width:stretch", "10,10 100x10")]
    public void Control_Nothing_Is_Zoomed_Without_Native_Zoom(string style, string expected)
    {
        var page = new LayoutTestPage("1000px", scalesFont: true);
        MarkupBoxes.Add(page.Block, InContainer("overflow:hidden;position:relative", style));

        AssertPlaceTwice(expected, page, ById(page, "c"), ById(page, "b"), nativeZoom: false);
    }

    /// <summary>
    /// The container, with the declarations of <paramref name="container"/>, and in it the box, with those of
    /// <paramref name="style"/> and with <paramref name="content"/> in it, or that alone.
    /// </summary>
    private static string InContainer(string container, string? style = null, string content = "", string id = "b") =>
        $"<div style='zoom:2'><div id='c' style='width:100px;height:100px;{container}'>"
        + (style is null ? content : $"<div id='{id}' style='zoom:2;width:10px;height:10px;{style}'>{content}</div>")
        + "</div></div>";

    /// <summary>
    /// Lays a page with <paramref name="markup"/> out twice, and asserts each time where the element <c>b</c> is from the top left of
    /// the element <c>c</c>, which is at that of the page, and how large it is.
    /// </summary>
    private static void AssertPlace(string expected, string markup, string rules = "")
    {
        var page = new LayoutTestPage("1000px", scalesFont: true);
        MarkupBoxes.Add(page.Block, markup);

        AssertPlaceTwice(expected, page, ById(page, "c"), ById(page, "b"), rules);
    }

    private static CssBox ById(LayoutTestPage page, string id) =>
        MarkupBoxes.InDocumentOrder(page.Root).First(box => box.HtmlTag?.TryGetAttribute("id", null) == id);

    private static void AssertPlaceTwice(
        string expected, LayoutTestPage page, CssBox container, CssBox box, string rules = "", bool nativeZoom = true)
    {
        for (int layout = 1; layout <= 2; layout++)
        {
            bool previous = NativeZoom.Enabled;
            NativeZoom.Enabled = nativeZoom;
            NativeAnchorPlacement.Enabled = true;
            NativeAnchorPlacement.PositionTryRules = PositionTryRule.Parse(rules);
            try
            {
                page.Layout();
            }
            finally
            {
                NativeZoom.Enabled = previous;
                NativeAnchorPlacement.Enabled = false;
                NativeAnchorPlacement.PositionTryRules = null;
            }

            RectangleF at = box.BorderBox, from = container.BorderBox;
            Assert.Equal($"layout {layout}: {expected}",
                $"layout {layout}: {Rounded(at.X - from.X)},{Rounded(at.Y - from.Y)} {Rounded(at.Width)}x{Rounded(at.Height)}");
        }
    }
}
