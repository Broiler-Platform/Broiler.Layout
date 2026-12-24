using System.Drawing;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// An absolutely or fixed positioned box between its <c>left</c> and its <c>right</c> that does not fill the space there, as an
/// image seldom does, goes by one of the two, and the other gives way (CSS2.1 §10.3.7, §10.3.8): <c>right</c>, or where its
/// containing block starts at the right, as right-to-left text does, <c>left</c>.
/// </summary>
/// <remarks>
/// <para>
/// It was always <c>right</c> that gave way: with <c>left: 10px; right: 10px</c>, an image in right-to-left text was 10px from
/// the left of it, and not from the right.
/// </para>
/// <para>
/// The image is 20px by 12px by nature, and what it is positioned against is 200px wide. The numbers are Chromium 159's, from the
/// left of that, after a second layout as after the first.
/// </para>
/// </remarks>
public sealed class RightToLeftInsetTests
{
    private const string Between = "left:10px;right:10px;";

    /// <summary>
    /// In a block, and fixed in a view that is as wide, on a page of that direction. The first number is how far the image is
    /// from the left in left-to-right text, and the second in right-to-left text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Between, 10, 170)]
    [InlineData("left:0;right:0", 0, 180)]
    [InlineData("left:10%;right:25%", 20, 130)]
    [InlineData("left:-10px;right:-10px", -10, 190)]
    [InlineData("left:calc(50% - 10px);right:10px", 90, 170)]
    [InlineData(Between + "margin:0 7px 0 3px", 13, 163)]
    [InlineData(Between + "margin:0 5%", 20, 160)]
    [InlineData(Between + "margin:0 -6px 0 -4px", 6, 176)]
    [InlineData(Between + "width:50%", 10, 90, 100, 60)]
    [InlineData(Between + "width:100%;max-width:50px", 10, 140, 50, 30)]
    [InlineData(Between + "width:100%;max-width:25%;margin:0 7px 0 3px", 13, 133, 50, 30)]
    [InlineData(Between + "max-width:5%", 10, 180, 10, 6)]
    [InlineData(Between + "min-width:50px", 10, 140, 50, 30)]
    [InlineData(Between + "height:30px", 10, 140, 50, 30)]
    [InlineData(Between + "padding:5px;border:1px solid", 10, 158, 32, 24)]
    [InlineData(Between + "width:40px;padding:5px;box-sizing:border-box", 10, 150, 40, 28)]
    public void An_Image_Between_Two_Insets_Is_At_The_Start(
        string style, double leftToRight, double rightToLeft, double width = 20, double height = 12)
    {
        AssertPlaces(style, leftToRight, rightToLeft, width, height);
        AssertPlaces("display:block;" + style, leftToRight, rightToLeft, width, height);
    }

    /// <summary>
    /// Where there is too little room between the insets, or none, the image sticks out at the end, to the left in right-to-left
    /// text. <c>auto</c> margins are nothing then, if both are.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Between + "width:300px", 10, -110, 300, 180)]
    [InlineData(Between + "width:300px;margin:0 auto", 10, -110, 300, 180)]
    [InlineData(Between + "width:300px;margin:0 7px 0 3px", 13, -117, 300, 180)]
    [InlineData("left:150px;right:150px", 150, 30, 20, 12)]
    public void One_That_Is_Too_Wide_Sticks_Out_At_The_End(
        string style, double leftToRight, double rightToLeft, double width, double height) =>
        AssertPlaces(style, leftToRight, rightToLeft, width, height);

    /// <summary>
    /// Controls, which pass before and after: with one inset or none, with a margin that takes what the image leaves, or aligned
    /// by <c>justify-self</c>, nothing gives way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:10px", 10, 10)]
    [InlineData("right:10px", 170, 170)]
    [InlineData("margin:0 7px 0 3px", 3, 173)]
    [InlineData(Between + "margin:0 auto", 90, 90)]
    [InlineData(Between + "margin:0 5px 0 auto", 165, 165)]
    [InlineData(Between + "margin:0 auto 0 5px", 15, 15)]
    [InlineData(Between + "justify-self:center", 90, 90)]
    [InlineData(Between + "justify-self:left", 10, 10)]
    public void Control_Nothing_Gives_Way(string style, double leftToRight, double rightToLeft) =>
        AssertPlaces(style, leftToRight, rightToLeft, 20, 12);

    /// <summary>
    /// It is the direction of the containing block that counts, and not that of the block that the image is in, or its own. One
    /// that is fixed goes by the view, which is left-to-right here, unless something around it holds it, as a transform does.
    /// In a grid, the containing block is the area between the lines that the image names, 60px wide from 90px on here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div style='position:relative;*'><div style='direction:rtl'>{0}</div></div>", 10)]
    [InlineData("<div style='position:relative;direction:rtl;*'><div style='direction:ltr'>{0}</div></div>", 170)]
    [InlineData("<div style='position:relative;*'>{0}</div>", 10, "direction:rtl")]
    [InlineData("<div style='position:relative;direction:rtl;*'>{0}</div>", 170, "direction:ltr")]
    [InlineData("<div style='position:relative;direction:rtl;*'>{0}</div>", 10, "position:fixed")]
    [InlineData("<div style='transform:translateX(0);direction:rtl;*'>{0}</div>", 170, "position:fixed")]
    [InlineData("<div style='direction:rtl;*'><span style='position:relative'><b style='display:inline-block;width:80px;height:9px'></b>{0}</span></div>", 170)]
    [InlineData("<div style='direction:rtl;*'><span style='position:relative;direction:ltr'><b style='display:inline-block;width:80px;height:9px'></b>{0}</span></div>", 130)]
    [InlineData("<div style='position:relative;display:flex;direction:rtl;*'>{0}</div>", 170)]
    [InlineData("<div style='position:relative;display:grid;grid-template-columns:50px 60px 70px;direction:rtl;*'>{0}</div>", 120, "grid-column:2 / 3")]
    [InlineData("<div style='position:relative;display:grid;grid-template-columns:50px 60px 70px;*'>{0}</div>", 60, "grid-column:2 / 3")]
    public void The_Direction_Is_That_Of_The_Containing_Block(string markup, double left, string image = "") =>
        Assert.Equal((left, 20, 12), PlaceOf(
            markup.Replace("*", "width:200px;height:50px").Replace("{0}", $"<img src='20x12' style='position:absolute;top:0;{Between}{image}'/>")));

    /// <summary>
    /// Vertical text starts across the page where its first line is, whatever its direction: at the right, unless its lines go
    /// from left to right.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl", 170)]
    [InlineData("vertical-lr", 10)]
    [InlineData("sideways-rl", 170)]
    [InlineData("sideways-lr", 10)]
    public void Vertical_Text_Starts_At_Its_First_Line(string writingMode, double left)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            Assert.Equal((left, 20, 12), PlaceOf(
                $"<div style='position:relative;width:200px;height:50px;writing-mode:{writingMode};direction:{direction}'>"
                + $"<img src='20x12' style='position:absolute;top:0;{Between}'/></div>"));
        }
    }

    /// <summary>
    /// The view has the direction of the body, which inherits it from the root element, for a fixed image and for one that nothing
    /// else contains.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<html style='display:block;direction:rtl'><body style='display:block'>*</body></html>", 170)]
    [InlineData("<html style='display:block'><body style='display:block;direction:rtl'>*</body></html>", 170)]
    [InlineData("<html style='display:block;direction:rtl'><body style='display:block;direction:ltr'>*</body></html>", 10)]
    [InlineData("<html style='display:block;direction:rtl'>*</html>", 170)]
    [InlineData("<html style='display:block'><body style='display:block'><div style='direction:rtl'>*</div></body></html>", 10)]
    public void The_View_Has_The_Direction_Of_The_Body(string markup, double left)
    {
        foreach (string position in new[] { "fixed", "absolute" })
        {
            var page = new LayoutTestPage("auto") { View = new SizeF(200, 50) };
            page.Root.Size = new SizeF(200, 50);
            var html = MarkupBoxes.Add(page.Root, markup.Replace("*", $"<img src='20x12' style='position:{position};top:0;{Between}'/>"));

            for (int layout = 1; layout <= 2; layout++)
            {
                page.Layout();
                Assert.Equal((position, $"{left},0,20,12"), (position, LayoutTestPage.Boxes(MarkupBoxes.Find(html, "img"))));
            }
        }
    }

    /// <summary>
    /// A frame is the view of the document in it, which has a direction of its own. The frame is 200px wide here, and 20px from
    /// the left of the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "rtl", 20 + 170)]
    [InlineData("rtl", "ltr", 20 + 10)]
    public void A_Frame_Has_The_Direction_Of_Its_Document(string pageDirection, string direction, double left)
    {
        foreach (string position in new[] { "fixed", "absolute" })
        {
            var page = new LayoutTestPage("auto");
            page.Root.Direction = pageDirection;

            // As Broiler.HTML puts the document of an <iframe> there. It is laid out after the page.
            var context = LayoutTestPage.Styled(LayoutTestPage.Styled(page.Block, "margin-left:20px;width:200px;height:50px"), "display:none");
            context.IsNestedBrowsingContextRoot = true;
            MarkupBoxes.Add(context, $"<html style='display:block;direction:{direction}'><body style='display:block'>"
                + $"<img src='20x12' style='position:{position};top:0;{Between}'/></body></html>");

            for (int layout = 1; layout <= 2; layout++)
            {
                page.Layout();
                Assert.Equal((position, $"{left},0,20,12"), (position, LayoutTestPage.Boxes(MarkupBoxes.Find(context, "img"))));
            }
        }
    }

    /// <summary>
    /// So it is with every other box that has a width of its own, or as its content, its limits or its cells have it. One that
    /// fills the space between its insets is at both.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div style='position:absolute;width:50px;*'></div>", 10, 140, 50)]
    [InlineData("<div style='position:absolute;max-width:50px;*'></div>", 10, 140, 50)]
    [InlineData("<div style='position:absolute;min-width:250px;*'></div>", 10, -60, 250)]
    [InlineData("<div style='position:absolute;width:fit-content;*'><div style='width:30px;height:5px'></div></div>", 10, 160, 30)]
    [InlineData("<div style='position:absolute;height:20px;aspect-ratio:2;*'></div>", 10, 150, 40)]
    [InlineData("<div style='position:absolute;display:table;*'><div style='display:table-row'><div style='display:table-cell;width:30px;height:5px'></div></div></div>", 10, 160, 30)]
    [InlineData("<div style='position:absolute;display:table;width:60px;margin:0 7px 0 3px;*'><div style='display:table-row'><div style='display:table-cell;height:5px'></div></div></div>", 13, 123, 60)]
    [InlineData("<div style='position:absolute;display:table;width:300px;margin:0 auto;*'><div style='display:table-row'><div style='display:table-cell;height:5px'></div></div></div>", 10, -110, 300)]
    [InlineData("<div style='position:absolute;*'></div>", 10, 10, 180)]
    public void Other_Boxes_Are_At_The_Start_Too(string markup, double leftToRight, double rightToLeft, double width)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            var page = new LayoutTestPage("200px");
            LayoutTestPage.Style(page.Block, $"position:relative;height:50px;direction:{direction}");
            var box = MarkupBoxes.Add(page.Block, markup.Replace("*", "top:0;" + Between));

            for (int layout = 1; layout <= 2; layout++)
            {
                page.Layout();
                Assert.Equal((direction, (left, width)), (direction, LayoutTestPage.Place(page.Block, box)));
            }
        }
    }

    /// <summary>
    /// One that fills the space between its insets is where it is in left-to-right text to the last bit. Counted from the right,
    /// it would be off by what is lost in rounding, and that can put its edge on another pixel.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("100.1px")]
    [InlineData("200.7px")]
    [InlineData("333.3px")]
    public void One_That_Fills_The_Space_Is_Exactly_At_Its_Left(string width)
    {
        Assert.Equal(LeftIn("ltr"), LeftIn("rtl"));

        float LeftIn(string direction)
        {
            var page = new LayoutTestPage(width);
            LayoutTestPage.Style(page.Block, $"position:relative;height:50px;direction:{direction}");
            var box = LayoutTestPage.Styled(page.Block, "position:absolute;top:0;left:33.3px;right:1.1px");
            page.Layout();
            return box.Location.X;
        }
    }

    /// <summary>Laid out again in a block of another width, the image is as far from the right of that.</summary>
    [Fact(Timeout = 600000)]
    public void It_Stays_At_The_Right_Of_A_Block_That_Gets_Another_Width()
    {
        var page = new LayoutTestPage("200px");
        LayoutTestPage.Style(page.Block, "position:relative;height:50px;direction:rtl");
        var image = MarkupBoxes.Add(page.Block, $"<img src='20x12' style='position:absolute;top:0;{Between}'/>");

        foreach (var (width, left) in new[] { ("200px", 170), ("300px", 270), ("25px", -5), ("200px", 170) })
        {
            page.Block.Width = width;
            page.Layout();
            Assert.Equal((width, (left, 20)), (width, LayoutTestPage.Place(page.Block, image)));
        }
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space first, 99999px, to find how wide its content is. The image is at
    /// its <c>left</c> there. At its <c>right</c>, it would make the page as wide as that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<img src='20x12' style='position:absolute;top:0;left:10px;right:10px'/>", 30)]
    [InlineData("<div style='position:absolute;top:0;left:10px;right:10px;width:20px;height:12px'></div>", 30)]
    public void It_Does_Not_Make_A_Page_Of_No_Given_Width_Wider(string markup, double left)
    {
        var page = new LayoutTestPage("auto");
        var block = MarkupBoxes.Add(page.Block, $"<div style='position:relative;direction:rtl'>{markup}<div style='width:60px;height:30px'></div></div>");
        var box = MarkupBoxes.InDocumentOrder(block).First(static box => box.Position == "absolute");
        var environment = page.Root.LayoutEnvironment;

        page.Root.Size = new SizeF(99999, 0);
        page.Layout();
        Assert.Equal(60, environment.ActualSize.Width, 1);

        page.Root.Size = new SizeF(environment.ActualSize.Width, 0);
        environment.ActualSize = SizeF.Empty;
        page.Layout();
        Assert.Equal(60, environment.ActualSize.Width, 1);
        Assert.Equal(left, box.Location.X, 1);
    }

    /// <summary>
    /// Asserts the place across and the size of an image with the declarations of <paramref name="style"/> in both directions:
    /// positioned in a block that is 200px wide, and fixed in a view that is.
    /// </summary>
    private static void AssertPlaces(string style, double leftToRight, double rightToLeft, double width, double height)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            string image = $"<img src='20x12' style='top:0;{style};position:";

            Assert.Equal((direction, (left, width, height)), (direction, PlaceOf(
                $"<div style='position:relative;width:200px;height:50px;direction:{direction}'>{image}absolute'/></div>")));
            Assert.Equal((direction, "fixed", (left, width, height)), (direction, "fixed", PlaceOf(
                $"<div>{image}fixed'/></div>", page =>
                {
                    page.View = page.Root.Size = new SizeF(200, 50);
                    page.Root.Direction = page.Block.Direction = direction;
                })));
        }
    }

    /// <summary>How far the image in <paramref name="markup"/> is from the left of the page, how wide it is and how tall.</summary>
    private static (double Left, double Width, double Height) PlaceOf(string markup, Action<LayoutTestPage>? prepare = null)
    {
        var page = new LayoutTestPage("auto");
        prepare?.Invoke(page);
        MarkupBoxes.Add(page.Block, markup);
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();

        var image = Assert.IsType<CssBoxImage>(MarkupBoxes.Find(page.Block, "img"));
        var place = Place();

        page.Layout();
        Assert.Equal(place, Place());
        return place;

        (double, double, double) Place() =>
            (Math.Round(image.Location.X, 1), Math.Round(image.Size.Width, 1), Math.Round(image.Size.Height, 1));
    }
}
