using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// How large a menu with something in it is that has its size from an anchor, or its room, and how what is in it goes by that.
/// The numbers are Chromium 159's, in a window of 1024×768px. The button is 200×40px, 300px from the left and 400px down the
/// page unless a test says otherwise, and the menu is fixed in the window.
/// </summary>
public sealed class AnchoredSizeTests
{
    private const string BothSides = "top:anchor(bottom);left:anchor(left);right:anchor(right)";

    /// <summary>Pieces of 40×20px, between which a line can end: a text that no font has a say in.</summary>
    private static string Pieces(int count) =>
        string.Join("<wbr>", Enumerable.Repeat("<b style='display:inline-block;width:40px;height:20px;vertical-align:top'></b>", count));

    private static string Rows(int count, string style = "") =>
        string.Concat(Enumerable.Repeat($"<div style='height:20px;{style}'></div>", count));

    /// <summary>Between both sides of its button it is as wide as that, or has that for its text, and next to it that has the room up to the window's edge.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides, "300,440,200,20", "300,440,200,120")]
    [InlineData(BothSides + ";width:fit-content", "300,440,80,20", "300,440,200,120")]
    [InlineData(BothSides + ";width:max-content", "300,440,80,20", "300,440,1200,20")]
    [InlineData(BothSides + ";padding:5px 7px;border:2px solid;margin:3px 10px", "310,443,180,34", "310,443,180,174")]
    [InlineData(BothSides + ";padding:5px;box-sizing:border-box;margin:3px 10px", "310,443,180,30", "310,443,180,170")]
    [InlineData(BothSides + ";justify-self:start", "300,440,80,20", "300,440,200,120")]
    [InlineData(BothSides + ";justify-self:end", "420,440,80,20", "300,440,200,120")]
    [InlineData(BothSides + ";justify-self:center", "360,440,80,20", "300,440,200,120")]
    [InlineData(BothSides + ";justify-self:anchor-center", "360,440,80,20", "300,440,200,120")]
    [InlineData(BothSides + ";justify-self:stretch", "300,440,200,20", "300,440,200,120")]
    [InlineData(BothSides + ";max-width:100px", "300,440,100,20", "300,440,100,300")]
    [InlineData(BothSides + ";width:50%", "300,440,512,20", "300,440,512,60")]
    [InlineData(BothSides + ";margin-left:auto", "300,440,200,20", "300,440,200,120")]
    [InlineData("top:anchor(bottom);left:anchor(left);right:20px", "300,440,704,20", "300,440,704,40")]
    [InlineData("top:anchor(bottom);left:anchor(right)", "500,440,80,20", "500,440,524,60")]
    [InlineData("top:anchor(bottom);right:anchor(left)", "220,440,80,20", "0,440,300,100")]
    [InlineData("position-area:right", "500,410,80,20", "500,390,524,60")]
    [InlineData("position-area:left", "220,410,80,20", "0,370,300,100")]
    [InlineData("position-area:right;right:30px", "914,410,80,20", "500,390,494,60")]
    [InlineData("position-area:bottom", "360,440,80,20", "0,440,1024,40")]
    [InlineData("position-area:bottom center", "360,440,80,20", "300,440,200,120")]
    [InlineData("position-area:bottom center;justify-self:stretch", "300,440,200,20", "300,440,200,120")]
    [InlineData("position-area:bottom center;width:75%", "325,440,150,20", "325,440,150,200")]
    public void It_Has_The_Room_That_Its_Button_Leaves(string style, string withTwo, string withThirty)
    {
        Assert.Equal(withTwo, PlaceOf(style, Pieces(2)));
        Assert.Equal(withThirty, PlaceOf(style, Pieces(30)));
    }

    /// <summary>It can be as wide as its button, or at the least or at the most, wherever it is.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:bottom span-right;width:anchor-size(width)", "300,440,200,20", "300,440,200,120")]
    [InlineData("position-area:bottom span-right;min-width:anchor-size(width)", "300,440,200,20", "300,440,724,40")]
    [InlineData("position-area:bottom span-right;max-width:anchor-size(width)", "300,440,80,20", "300,440,200,120")]
    [InlineData("position-area:bottom span-right;width:calc(anchor-size(width) + 2 * 25px);box-sizing:border-box;padding:0 10px", "300,440,250,20", "300,440,250,120")]
    [InlineData("position-area:bottom span-right;width:anchor-size(--b width)", "300,440,200,20", "300,440,200,120")]
    [InlineData("top:anchor(bottom);left:anchor(left);width:anchor-size(width)", "300,440,200,20", "300,440,200,120")]
    [InlineData("top:anchor(bottom);right:anchor(right);min-width:anchor-size(width)", "300,440,200,20", "0,440,500,60")]
    [InlineData("top:30px;right:40px;width:anchor-size(width)", "784,30,200,20", "784,30,200,120")]
    [InlineData("width:anchor-size(width)", "0,440,200,20", "0,440,200,120")]
    public void It_Is_As_Wide_As_Its_Button(string style, string withTwo, string withThirty)
    {
        Assert.Equal(withTwo, PlaceOf(style, Pieces(2)));
        Assert.Equal(withThirty, PlaceOf(style, Pieces(30)));
    }

    /// <summary>A size by an anchor that is not there is none, also on a page without any.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:anchor-size(width)", "40,30,80,20")]
    [InlineData("width:calc(anchor-size(width) + 50px)", "40,30,80,20")]
    [InlineData("width:anchor-size(width);right:100px", "40,30,884,20")]
    [InlineData("height:anchor-size(height)", "40,30,80,20")]
    [InlineData("min-width:anchor-size(width)", "40,30,80,20")]
    [InlineData("max-width:anchor-size(width)", "40,30,80,20")]
    [InlineData("min-height:anchor-size(height)", "40,30,80,20")]
    [InlineData("max-height:anchor-size(height)", "40,30,80,20")]
    public void Its_Button_Is_Not_There(string style, string expected)
    {
        Assert.Equal(expected, PlaceOf("top:30px;left:40px;position-anchor:--none;" + style, Pieces(2)));
        Assert.Equal(expected, PlaceOf("top:30px;left:40px;" + style, Pieces(2), button: "none"));
    }

    /// <summary>A menu without its button is where it would be without a word on that, and is seen there.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:bottom")]
    [InlineData("position-area:bottom;position-visibility:anchors-visible")]
    [InlineData("position-area:bottom;position-visibility:anchors-valid", "none")]
    public void It_Is_Seen_Without_Its_Button(string style, params string[] buttons)
    {
        foreach (string button in buttons.Length > 0 ? buttons : ["--b", "none"])
        {
            var menu = Menu(LayOut("position-anchor:--none;" + style, Pieces(2), button: button));

            Assert.Equal(("0,440,80,20", false), (LayoutTestPage.Boxes(menu), menu.PositionHidden));
        }
    }

    /// <summary>The sides and the name can be left out, and what follows a comma counts where there is no such button.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:anchor-size()", "40,30,200,20")]
    [InlineData("height:anchor-size()", "40,30,80,40")]
    [InlineData("width:anchor-size(self-inline)", "40,30,200,20")]
    [InlineData("width:anchor-size(--b)", "40,30,200,20")]
    [InlineData("width:anchor-size(width --b)", "40,30,200,20")]
    [InlineData("width:anchor-size(width, 77px)", "40,30,200,20")]
    [InlineData("width:anchor-size(width, calc(20px + (2 * 15px)))", "40,30,200,20")]
    [InlineData("width:anchor-size(--none width, 77px)", "40,30,77,40")]
    [InlineData("width:anchor-size(--none width, anchor-size(--b height))", "40,30,40,40")]
    [InlineData("width:anchor-size(--none width, calc(20px + (2 * 15px)))", "40,30,50,40")]
    [InlineData("width:calc(anchor-size(--none width, 60px) + anchor-size(--b height, 1px))", "40,30,100,20")]
    [InlineData("width:anchor-size(, 70px);position-anchor:--none", "40,30,80,20")]
    [InlineData("width:anchor-size(width", "40,30,80,20")]
    public void Its_Size_Can_Be_Said_In_Many_Ways(string style, string expected) =>
        Assert.Equal(expected, PlaceOf("top:30px;left:40px;" + style, Pieces(2)));

    /// <summary>The same down the page: beside its button, or down to an edge of the window. A percentage is one of its area.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:anchor(right);top:anchor(top);bottom:anchor(bottom)", 1, "500,400,60,40")]
    [InlineData("left:anchor(right);top:anchor(top);bottom:anchor(bottom)", 3, "500,400,60,40")]
    [InlineData("left:anchor(right);top:anchor(top);height:anchor-size(height)", 1, "500,400,60,40")]
    [InlineData("left:anchor(left);top:anchor(bottom);bottom:20px", 2, "300,440,60,308")]
    [InlineData("position-area:bottom span-right;max-height:anchor-size(height);overflow:auto", 4, "300,440,60,40")]
    [InlineData("position-area:bottom span-right;max-height:100%;overflow:auto", 40, "300,440,60,328")]
    [InlineData("position-area:bottom span-right;height:50%", 4, "300,440,60,164")]
    [InlineData("position-area:bottom span-right;align-self:stretch", 4, "300,440,60,328")]
    public void It_Is_As_Tall_As_Its_Room(string style, int rows, string expected) =>
        Assert.Equal(expected, PlaceOf("width:60px;" + style, Rows(rows)));

    /// <summary>What is in it is laid out for that size.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "<div style='height:20px'></div>", "300,440,200,20")]
    [InlineData("", "<div style='height:20px;width:50%'></div>", "300,440,100,20")]
    [InlineData("", "<div style='height:20px;width:320px'></div>", "300,440,320,20")]
    [InlineData("display:flex;flex-direction:column", "<div style='height:20px'></div>", "300,440,200,20")]
    [InlineData("display:flex", "<div style='height:20px;flex-grow:1'></div><div style='width:50px'></div>", "300,440,150,20")]
    [InlineData("display:grid;grid-template-columns:1fr 3fr", "<div style='height:20px'></div><div></div>", "300,440,50,20")]
    [InlineData("top:anchor(top);bottom:anchor(bottom)", "<div style='height:50%'></div>", "300,400,200,20")]
    public void What_Is_In_It_Goes_By_That(string style, string content, string expected) =>
        Assert.Equal(expected, LayoutTestPage.Boxes(Menu(LayOut($"{BothSides};{style}", content)).Boxes[0]));

    /// <summary>One with a ratio of its own has its width from its height, and its height from its width.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides, "300,440,200,100")]
    [InlineData("position-area:bottom span-right;min-width:anchor-size(width)", "300,440,200,100")]
    [InlineData("left:anchor(right);top:anchor(top);bottom:anchor(bottom)", "500,400,80,40")]
    [InlineData("position-area:right;height:anchor-size(height)", "500,400,80,40")]
    public void It_Has_A_Ratio(string style, string expected) =>
        Assert.Equal(expected, PlaceOf("aspect-ratio:2;" + style, "<div></div>"));

    /// <summary>What was scrolled in it stays so, and what sticks to its edge does.</summary>
    [Fact(Timeout = 600000)]
    public void What_Is_In_It_Is_Scrolled()
    {
        var menu = Menu(LayOut(
            BothSides + ";height:50px;overflow:auto", "<div style='position:sticky;top:0;height:10px'></div>" + Rows(6), menu: "data-broiler-scroll-top='30'"));

        Assert.Equal("300,440,200,50 300,440,200,10 300,420,200,20 300,440,200,20", LayoutTestPage.Boxes(menu, menu.Boxes[0], menu.Boxes[1], menu.Boxes[2]));
    }

    /// <summary>A menu of a button in the menu goes by where that is and how large it is now.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("top:anchor(top);left:anchor(right)", "500,480,80,20")]
    [InlineData(BothSides, "300,500,200,20")]
    [InlineData("position-area:right;width:anchor-size(width)", "500,480,200,20")]
    public void There_Is_Another_In_It(string style, string expected)
    {
        var menu = Menu(LayOut(BothSides,
            $"{Rows(2)}<div style='height:20px;anchor-name:--c'></div><div style='position:fixed;position-anchor:--c;{style}'>{Pieces(2)}</div>"));

        Assert.Equal("300,440,200,60 300,480,200,20 " + expected, LayoutTestPage.Boxes(menu, menu.Boxes[2], menu.Boxes[3]));
    }

    /// <summary>Without insets it stays where it was, which a flex container centres, and text from right to left begins at the right.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;justify-content:center;height:60px", "", "412,440,200,120")]
    [InlineData("display:flex;justify-content:center;height:60px", "top:30px", "412,30,200,120")]
    [InlineData("direction:rtl", "", "824,440,200,120")]
    [InlineData("direction:rtl", "top:anchor(bottom)", "824,440,200,120")]
    [InlineData("position:relative;margin-left:50px", "", "50,440,200,120")]
    public void It_Stays_Where_The_Flow_Has_It(string around, string style, string expected) =>
        Assert.Equal(expected, PlaceOf("width:anchor-size(width);" + style, Pieces(30), around: around));

    /// <summary>
    /// Each of its places can have another size, by its room or by a rule, and the first one counts that it fits in. That is
    /// one in the window as the page is scrolled then (<see cref="CssBox.PageScrollAttr"/>).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides + ";position-try-fallbacks:flip-block", 400, 0, 20, "300,0,200,400")]
    [InlineData("position-area:bottom span-right;width:120px;height:60px;position-try-fallbacks:--s", 400, 0, 2, "300,440,120,60")]
    [InlineData("position-area:bottom span-right;width:120px;height:60px;position-try-fallbacks:--s", 720, 0, 2, "300,690,200,30")]
    [InlineData("position-area:bottom span-right;width:120px;height:60px;position-try-fallbacks:--s", 720, 100, 2, "300,760,120,60")]
    [InlineData("position-area:bottom span-right;width:120px;height:60px;position-try-fallbacks:--s", 1600, 1300, 2, "300,1640,120,60")]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left);width:50px;min-height:300px;position-try-fallbacks:flip-block", 600, 400, 4, "300,640,50,508")]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left);width:50px;min-height:300px;position-try-fallbacks:flip-block", 600, 100, 4, "300,20,50,480")]
    public void It_Falls_Back_To_A_Place_Of_Another_Size(string style, int down, int scrolled, int rows, string expected) =>
        Assert.Equal(expected, PlaceOf(style, Rows(rows), down, $"0 {scrolled}", rules: "@position-try --s { position-area: top span-right; width: 200px; height: 30px }"));

    /// <summary>A rule can take back what the style says, or a part of that, and give a size by the button or something else.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:1000px;top:10px;right:200px", "left: unset", "704,10,120,60")]
    [InlineData("left:1000px;top:10px;right:200px", "left: revert", "704,10,120,60")]
    [InlineData("left:1000px;top:10px;right:200px", "left: revert-layer", "1000,10,120,60")]
    [InlineData("left:1000px;position-area:bottom", "left: initial", "340,440,120,60")]
    [InlineData("left:950px;top:10px;right:20px", "width: unset; left: 500px", "500,10,504,60")]
    [InlineData("left:950px;top:10px;margin-left:30px", "margin-left: inherit; left: 500px", "500,10,120,60")]
    [InlineData("left:950px;right:0;top:10px;margin-left:30px", "margin-left: unset; left: 500px", "500,10,120,60")]
    [InlineData("left:950px;right:0;top:10px;margin-left:30px", "margin-left: auto; left: 500px", "904,10,120,60")]
    [InlineData("left:950px;top:10px;position-area:bottom right", "position-area: unset; left: 500px", "500,10,120,60")]
    [InlineData("left:950px;position-area:bottom right", "position-area: unset; left: 500px", "500,440,120,60")]
    [InlineData("left:950px;top:10px;right:0;justify-self:end", "justify-self: unset; left: 500px", "500,10,120,60")]
    [InlineData("left:2000px;top:10px", "left: anchor(left, 0px); top: anchor(bottom, 0px); width: anchor-size(width, 0px); height: anchor-size(height, 0px)", "300,440,200,40")]
    public void A_Rule_Can_Take_Something_Back(string style, string rule, string expected) =>
        Assert.Equal(expected, PlaceOf($"width:120px;height:60px;position-try-fallbacks:--r;{style}", Rows(1), rules: $"@position-try --r {{ {rule} }}"));

    /// <summary>It is laid out for each of them, and in the end for the one that it has.</summary>
    [Fact(Timeout = 600000)]
    public void It_Is_Laid_Out_For_Each_Of_Its_Places()
    {
        const string Rules = "@position-try --s { position-area: top span-right; width: 200px; height: 30px } @position-try --f { top: anchor(bottom); bottom: 20px } "
            + "@position-try --g { top: 100px; bottom: auto; left: anchor(right) } @position-try --l { left: 0; right: auto } "
            + "@position-try --w { position-area: bottom; width: auto } @position-try --c { bottom: auto; left: anchor(left) }";

        // There is more room at the second one, and the third one goes by the content again, after one that is filled.
        Assert.Equal("0,440,524,60", PlaceOf("position-area:right;right:500px;position-try-fallbacks:bottom", Pieces(30)));
        Assert.Equal("500,100,60,500", PlaceOf("bottom:anchor(top);left:anchor(left);width:60px;min-height:350px;position-try-fallbacks:--f, --g", Rows(25), rules: Rules));

        // The first one has a length, and all of the window.
        Assert.Equal("0,440,524,60", PlaceOf("position-area:right;right:500px;width:120px;position-try-fallbacks:--w", Pieces(30), rules: Rules));
        Assert.Equal("300,0,600,40", PlaceOf("top:0;bottom:0;left:anchor(right);width:600px;position-try-fallbacks:--c", Rows(2), rules: Rules));

        // It fits in the first one, where its own insets have it, or the button does.
        Assert.Equal("784,30,200,120", PlaceOf("right:40px;top:30px;width:anchor-size(width);position-try-fallbacks:--l", Pieces(30), rules: Rules));
        var menu = Menu(LayOut("position-area:bottom span-right;width:120px;height:60px;position-try-fallbacks:--s", Rows(2), rules: Rules));
        Assert.Equal("300,440,120,60 300,440,120,20", LayoutTestPage.Boxes(menu, menu.Boxes[0]));
    }

    /// <summary>
    /// Between its button and an edge of the window it is as large as there is room in the window, on a page that is
    /// scrolled. A button in a header can stay in the window then. The menu itself is where it is on a page that is not
    /// scrolled, as it is moved from there.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left)", 600, "0 400", "", "60,508")]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left)", 1600, "0 1300", "", "60,408")]
    [InlineData("bottom:anchor(top);top:20px;left:anchor(left)", 600, "0 400", "", "60,180")]
    [InlineData("position-area:bottom span-right;align-self:stretch", 1600, "0 1300", "", "60,428")]
    [InlineData("position-area:bottom span-right;max-height:100%;overflow:auto", 600, "0 400", "", "60,528")]
    [InlineData("position:absolute;top:anchor(bottom);bottom:20px;left:anchor(left)", 300, "0 100", "", "60,2980")]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left)", 300, "0 900", "position:sticky;top:10px", "60,698")]
    [InlineData("top:anchor(bottom);bottom:20px;left:anchor(left)", 300, "0 900", "position:fixed;top:10px;left:0;width:1024px", "60,698")]
    [InlineData("position:absolute;top:anchor(bottom);bottom:20px;left:anchor(left)", 300, "0 900", "position:fixed;top:10px;left:0;width:1024px", "60,3230")]
    [InlineData("width:auto;top:anchor(bottom);left:anchor(right)", 300, "200 100", "", "724,1080")]
    [InlineData("width:auto;position-area:right", 300, "200 100", "", "724,1080")]
    public void It_Has_The_Room_In_The_Window(string style, int down, string scrolled, string header, string size)
    {
        var place = PlaceOf("width:60px;" + style, "<div style='width:100%;height:1080px'></div>" + Pieces(30), down, scrolled, header).Split(',');

        Assert.Equal(size, style.StartsWith("width", StringComparison.Ordinal) ? $"{place[2]},{int.Parse(place[3]) - 40}" : $"{place[2]},{place[3]}");
    }

    /// <summary>The button of a menu in a menu goes with that.</summary>
    [Fact(Timeout = 600000)]
    public void The_Button_Is_In_A_Menu_On_A_Scrolled_Page()
    {
        var menu = Menu(LayOut("top:anchor(bottom);left:anchor(left);width:100px",
            $"{Rows(2)}<div style='height:20px;anchor-name:--c'></div><div style='position:fixed;position-anchor:--c;top:anchor(top);left:anchor(right);bottom:20px;width:60px'>{Rows(1)}</div>",
            600, "0 400"));

        Assert.Equal("300,640,100,60 400,680,60,468", LayoutTestPage.Boxes(menu, menu.Boxes[3]));
    }

    /// <summary>Two menus can each have the other for a button, and a third one goes with one of them.</summary>
    [Fact(Timeout = 600000)]
    public void They_Are_The_Buttons_Of_Each_Other()
    {
        var page = LayOut("top:anchor(bottom);left:anchor(left)", Rows(1), 600, "0 400", after:
            "<nav style='display:block;position:fixed;position-anchor:--d;anchor-name:--c;top:anchor(bottom);left:20px'>x</nav>"
            + "<nav style='display:block;position:fixed;position-anchor:--c;anchor-name:--d;top:anchor(bottom);left:20px'>x</nav>"
            + "<nav style='display:block;position:fixed;position-anchor:--c;top:anchor(bottom);bottom:20px;left:20px;width:60px'>x</nav><div style='height:3000px'></div>");

        // Laid out again, each finds the other one placed.
        LayOut(page);

        Assert.All(MarkupBoxes.FindAll(page.Root, "nav"), static menu => Assert.NotNull(menu.Anchored));
    }

    /// <summary>
    /// The page goes as far as what an anchor has placed on it, and not as far as that went before anyone knew where the
    /// anchor is. What a box scrolls over does not count, and nothing that is fixed in the window.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides, "", "1024,860")]
    [InlineData("top:anchor(bottom);left:anchor(left);width:anchor-size(width)", "", "1024,860")]
    [InlineData("bottom:anchor(top);left:anchor(left);width:anchor-size(width)", "", "1024,740")]
    [InlineData("top:300px;left:0;width:anchor-size(width)", "", "1024,740")]
    [InlineData("position-area:top", "", "1024,740")]
    [InlineData("position-area:bottom span-right;width:900px", "", "1200,780")]
    [InlineData(BothSides + ";height:50px;overflow:auto", "", "1024,790")]
    [InlineData(BothSides + ";height:50px", "", "1024,860")]
    [InlineData(BothSides + ";position:fixed", "", "1024,740")]
    [InlineData(BothSides, "position:fixed;top:700px;width:100px;height:20px", "1024,740")]
    public void The_Page_Goes_As_Far_As_It(string style, string around, string extent)
    {
        var size = LayOut("position:absolute;" + style, Pieces(30), 700, around: around, after: "").Extent;

        Assert.Equal(extent, $"{size.Width},{size.Height}");
    }

    /// <summary>What it was told for that is not what it says after it, and the next layout has the same.</summary>
    [Fact(Timeout = 600000)]
    public void The_Next_Layout_Has_The_Same()
    {
        var page = LayOut(BothSides + ";max-height:anchor-size(height);width:auto", Pieces(30));
        var menu = Menu(page);
        string first = LayoutTestPage.Boxes([menu, .. menu.Boxes]);
        Assert.StartsWith("300,440,200,40", first);
        Assert.Equal(("anchor(left)", "anchor(right)", "anchor(bottom)", "auto", "auto", "anchor-size(height)"),
            (menu.Left, menu.Right, menu.Top, menu.Bottom, menu.Width, menu.MaxHeight));

        LayOut(page);

        Assert.Equal(first, LayoutTestPage.Boxes([menu, .. menu.Boxes]));
    }

    /// <summary>What is around it can have vertical text.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides, "300,440,200,120")]
    [InlineData("position-area:right", "500,390,524,60")]
    public void It_Is_In_Vertical_Text(string style, string expected) =>
        Assert.Equal(expected, PlaceOf(style + ";writing-mode:horizontal-tb", Pieces(30), around: "writing-mode:vertical-rl"));

    /// <summary>A <c>zoom</c> makes what is in it larger, and not the button or its room.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(BothSides, "300,440,200,600")]
    [InlineData("position-area:right;width:anchor-size(width)", "500,120,200,600")]
    public void It_Is_Zoomed(string style, string expected)
    {
        NativeZoom.Enabled = true;
        try
        {
            Assert.Equal(expected, PlaceOf("zoom:2;" + style, Pieces(30)));
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    private static string PlaceOf(
        string style, string content, int down = 400, string scrolled = "0 0", string header = "", string around = "", string rules = "", string button = "--b") =>
        LayoutTestPage.Boxes(Menu(LayOut(style, content, down, scrolled, header, around, rules, button: button)));

    private static CssBox Menu(LayoutTestPage page) => MarkupBoxes.Find(page.Root, "nav");

    private static LayoutTestPage LayOut(
        string style, string content, int down = 400, string scrolled = "0 0", string header = "", string around = "", string rules = "",
        string menu = "", string after = "<div style='height:3000px'></div>", string button = "--b")
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, $"<html {CssBox.PageScrollAttr}='{scrolled}' style='display:block'><div style='height:{down}px'></div>"
            + $"<div style='{header}'><div style='width:200px;height:40px;margin-left:300px;anchor-name:{button}'></div></div>"
            + $"<div style='{around}'><nav {menu} style='display:block;position:fixed;position-anchor:--b;{style}'>{content}</nav></div>{after}</html>");
        LayOut(page, rules);
        return page;
    }

    private static void LayOut(LayoutTestPage page, string rules = "")
    {
        try
        {
            NativeAnchorPlacement.Enabled = true;
            NativeAnchorPlacement.PositionTryRules = PositionTryRule.Parse(rules);
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
            NativeAnchorPlacement.PositionTryRules = null;
        }
    }
}
