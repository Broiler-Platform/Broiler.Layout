using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image that is an item of a grid or of a column, with a percentage for its <c>height</c> or for a limit of that. It is
/// one of the row the image is in (CSS Grid §6.2), or of the height that the column has.
/// </summary>
/// <remarks>
/// <para>
/// The host puts such an image in an anonymous block, and that is the item. In a grid, the percentage was one of the height of
/// all the grid, and in a column one of that block, which is as tall as the image: with <c>height: 50%</c>, one was a quarter
/// as tall as the column.
/// </para>
/// <para>
/// Each page is 800px wide. The tests give where the container and the elements in it are, as
/// <c>left,top,width,height</c>, after each of three layouts. All numbers are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ItemImageHeightTests
{
    /// <summary>
    /// The row is as tall as the image is without the percentage, or as the grid makes it. The image is aligned in it by the
    /// height that it has with it.
    /// </summary>
    [Theory]
    [InlineData("height:80px", "<img src='300x200' style='max-height:100%'/>", "0,0,800,80 0,0,300,200")]
    [InlineData("height:80px;grid-template-rows:20px minmax(0,1fr)", "<div/><img src='300x200' style='display:block;height:100%'/>", "0,0,800,80 0,0,800,20 0,20,90,60")]
    [InlineData("height:80px;grid-template-rows:20px minmax(0,1fr)", "<div/><img src='300x200' style='display:block;width:100%;height:100%'/>", "0,0,800,80 0,0,800,20 0,20,800,60")]
    [InlineData("align-items:center", "<img src='20x40' style='height:50%'/>", "0,0,800,40 0,10,10,20")]
    [InlineData("align-items:end", "<img src='300x200' style='height:50%'/>", "0,0,800,200 0,100,150,100")]
    [InlineData("width:120px;aspect-ratio:1", "<img src='200x300' style='max-width:100%;max-height:100%'/>", "0,0,120,180 0,0,120,180")]
    [InlineData("width:120px;aspect-ratio:1", "<img src='200x300' style='max-height:50%'/>", "0,0,120,300 0,0,100,150")]
    [InlineData("width:120px;aspect-ratio:1", "<img src='30x20' style='width:100%;height:100%'/>", "0,0,120,120 0,0,120,120")]
    [InlineData("width:120px;aspect-ratio:1;min-height:0", "<img src='200x300' style='min-height:0;max-height:100%'/>", "0,0,120,120 0,0,80,120")]
    // Also in a block that is the item, which the grid stretches to its row.
    [InlineData("height:400px", "<div><img src='20x40' style='display:block;height:100%'/></div>", "0,0,800,400 0,0,800,400 0,0,200,400")]
    public void A_Percentage_Is_One_Of_The_Row(string grid, string items, string expected) =>
        AssertBoxes($"<div style='display:grid;{grid}'>{items}</div>", expected);

    /// <summary>
    /// A row is no shorter than the image, unless that has a <c>min-height</c>, or hides what overflows it (CSS Grid §6.6). So
    /// pages give the image <c>min-height: 0</c> for its <c>max-height: 100%</c> to have it fit in the grid.
    /// </summary>
    [Theory]
    [InlineData("height:80px", "<img src='300x200' style='min-height:0;max-height:100%'/>", "0,0,800,80 0,0,120,80")]
    [InlineData("height:80px", "<img src='300x200' style='overflow:hidden;max-height:100%'/>", "0,0,800,80 0,0,120,80")]
    [InlineData("height:80px", "<img src='300x200' style='min-height:0;height:50%'/>", "0,0,800,80 0,0,60,40")]
    [InlineData("height:80px", "<img src='300x200' style='min-height:0;max-height:100%;margin:5px 0'/>", "0,0,800,80 0,5,120,80")]
    [InlineData("height:80px;grid-template-rows:20px 1fr", "<div/><img src='300x200' style='display:block;min-height:0;width:100%;height:100%'/>", "0,0,800,80 0,0,800,20 0,20,800,60")]
    [InlineData("height:80px;grid-template-rows:1fr 1fr", "<img src='300x200' style='min-height:0;max-height:100%'/><img src='300x200' style='min-height:0;max-height:100%'/>", "0,0,800,80 0,0,60,40 0,40,60,40")]
    [InlineData("height:80px", "<img src='300x200' style='min-height:30px'/><img src='300x200' style='min-height:10px'/>", "0,0,800,80 0,0,300,200 0,50,300,200")]
    public void A_Row_Can_Be_Shorter_Than_An_Image_With_A_Least_Height(string grid, string items, string expected) =>
        AssertBoxes($"<div style='display:grid;{grid}'>{items}</div>", expected);

    /// <summary>
    /// The height of the row makes the image narrower or wider than its column, which was sized by the image without the
    /// percentage. The columns are sized once more by that (CSS Grid §12.1), and placed again.
    /// </summary>
    [Theory]
    [InlineData("justify-content:end", "<img src='300x200' style='height:50%'/>", "0,0,800,200 650,0,150,100")]
    [InlineData("justify-content:center", "<img src='300x200' style='max-height:50%'/>", "0,0,800,200 325,0,150,100")]
    [InlineData("justify-items:center;width:120px", "<img src='300x200' style='height:60%'/>", "0,0,120,200 0,0,180,120")]
    [InlineData("justify-content:start;grid-template-columns:auto auto", "<img src='40x20' style='display:block;height:50%'/><div style='width:10px;height:60px'/>", "0,0,800,60 0,0,60,30 60,0,10,60")]
    [InlineData("justify-content:start;grid-template-columns:auto auto;grid-template-rows:auto auto", "<img src='100x50' style='display:block;height:50%'/><div style='display:table;width:30px'><div style='height:20px'/></div>", "0,0,800,50 0,0,50,25 50,0,30,50 50,0,30,20")]
    [InlineData("justify-content:start;grid-template-columns:auto auto", "<img src='100x50' style='display:block;height:50%;margin:0 auto'/><div style='width:10px;height:10px'/>", "0,0,800,50 0,0,50,25 50,0,10,10")]
    [InlineData("grid-template-columns:min-content auto;width:200px", "<img src='100x50' style='display:block;max-height:50%'/><div style='height:10px'/>", "0,0,200,50 0,0,50,25 50,0,150,10")]
    // A percentage in the margins of the image refers to its column, and counts for nothing in how wide that is.
    [InlineData("justify-content:start;grid-template-columns:auto auto", "<img src='100x50' style='display:block;height:50%;margin:0 5%'/><div style='width:10px;height:10px'/>", "0,0,800,50 2.5,0,50,25 50,0,10,10")]
    [InlineData("justify-content:end;width:400px;grid-template-columns:auto auto", "<img src='100x50' style='display:block;max-height:50%;margin:0 5%'/><div style='width:10px;height:10px'/>", "0,0,400,50 342.5,0,50,25 390,0,10,10")]
    // The padding of an empty item beside the image is a percentage of its column, and of the columns as they are in the end.
    [InlineData("grid-template-columns:auto 1fr;width:300px", "<img src='100x50' style='display:block;max-height:25%'/><div style='height:10px;padding:5%'/>", "0,0,300,50 0,0,25,12.5 25,0,275,37.5")]
    // A percentage of the width of the column is not one of the image's in that, and lets it be as narrow as nothing.
    [InlineData("justify-content:center;height:80px", "<img src='30x30' style='max-width:50%;max-height:100%'/>", "0,0,800,80 385,0,15,15")]
    [InlineData("grid-template-columns:min-content auto;width:200px", "<img src='100x50' style='display:block;max-width:100%;max-height:50%'/><div style='height:10px'/>", "0,0,200,10 0,0,0,0 0,0,200,10")]
    public void The_Columns_Are_As_Wide_As_The_Image_Is_In_Its_Row(string grid, string items, string expected) =>
        AssertBoxes($"<div style='display:grid;{grid}'>{items}</div>", expected);

    /// <summary>
    /// A grid that is as wide as its content is no wider than its images are in their rows, wherever it places its columns, and
    /// what is beside it follows there. That goes for rows whose heights take no layout to find: with images alone in them, or
    /// items with nothing in them.
    /// </summary>
    [Theory]
    [InlineData("", "<img src='200x300' style='height:50%'/>", "0,0,800,300 0,0,100,300 0,0,100,150 100,0,30,10")]
    [InlineData("height:40px", "<img src='200x80' style='max-height:100%'/>", "0,0,800,40 0,0,200,40 0,0,200,80 200,0,30,10")]
    [InlineData("height:40px", "<img src='200x80' style='max-height:50%'/>", "0,0,800,40 0,0,100,40 0,0,100,40 100,0,30,10")]
    [InlineData("min-height:120px", "<img src='200x80' style='height:50%'/>", "0,0,800,120 0,0,150,120 0,0,150,60 150,0,30,10")]
    [InlineData("grid-template-rows:40px", "<img src='200x80' style='height:100%'/>", "0,0,800,40 0,0,100,40 0,0,100,40 100,0,30,10")]
    [InlineData("height:80px;grid-template-rows:1fr 1fr", "<img src='200x80' style='display:block;height:100%;min-height:0'/><div/>", "0,0,800,80 0,0,100,80 0,0,100,40 0,40,100,40 100,0,30,10")]
    [InlineData("grid-template-columns:auto auto", "<img src='200x80' style='display:block;height:50%'/><div style='width:10px;height:10px'/>", "0,0,800,80 0,0,110,80 0,0,100,40 100,0,10,10 110,0,30,10")]
    [InlineData("height:80px;grid-template-rows:repeat(auto-fit,minmax(20px,1fr))", "<img src='200x80' style='height:50%;min-height:0'/>", "0,0,800,80 0,0,100,80 0,0,100,40 100,0,30,10")]
    [InlineData("aspect-ratio:2", "<img src='30x30' style='height:50%'/>", "0,0,800,30 0,0,15,30 0,0,15,15 15,0,30,10")]
    [InlineData("", "<img src='200x80' style='height:50%;margin:10px 0'/>", "0,0,800,100 0,0,125,100 0,10,125,50 125,0,30,10")]
    public void A_Grid_Is_No_Wider_Than_Its_Images_In_Their_Rows(string grid, string items, string expected)
    {
        foreach (string justify in new[] { "start", "center", "end" })
        {
            AssertBoxes("<div style='display:flex;align-items:flex-start'>"
                + $"<div style='display:grid;justify-content:{justify};{grid}'>{items}</div><div style='width:30px;height:10px'/></div>", expected);
        }
    }

    /// <summary>
    /// The rows are those that it has while it is measured, and not those of its last layout. By these, a grid with a ratio was
    /// 30px wide in the first layout, and half of that in the next.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "0,0,800,30 0,0,30,30 0,0,30,30")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "0,0,800,30 0,0,60,30 0,0,30,30")]
    public void Control_A_Grid_Is_Not_Measured_By_The_Rows_Of_Its_Last_Layout(string around, string expected)
    {
        const string Grid = "<div style='display:grid;aspect-ratio:2'><img src='30x30' style='height:100%'/></div>";

        AssertBoxes($"<div style='{around}'>{Grid}</div>", expected);
        AssertBoxes($"<div style='display:flex;flex-direction:column'><div style='{around}'>{Grid}</div></div>", $"0,0,800,30 {expected}");
    }

    /// <summary>Control: a row stretches the grid to the height that the image gives it, and its rows with it.</summary>
    [Theory]
    [InlineData("", "<img src='300x200' style='height:100%'/>", "0,0,800,300 0,0,300,300 0,0,450,300")]
    [InlineData("width:64px", "<img src='200x300' style='height:25%'/>", "0,0,800,300 0,0,64,300 0,0,50,75")]
    public void Control_A_Percentage_Is_One_Of_The_Row_In_A_Stretched_Grid(string style, string items, string expected) =>
        AssertBoxes($"<div style='display:flex'><div style='display:grid;aspect-ratio:1;{style}'>{items}</div></div>", expected);

    /// <summary>In a column that is 200px by 200px, by its <c>height</c> or by an aspect ratio.</summary>
    [Theory]
    [InlineData("", "<img src='30x30' style='height:50%'/>", "0,0,200,100")]
    [InlineData("", "<img src='30x30' style='display:block;height:60%'/><div style='flex-grow:1'/>", "0,0,200,120 0,120,200,80")]
    [InlineData("", "<img src='30x30' style='display:block;max-height:50%'/><div style='height:10px'/>", "0,0,200,100 0,100,200,10")]
    [InlineData("align-items:center", "<img src='30x30' style='height:50%'/>", "50,0,100,100")]
    public void A_Percentage_Is_One_Of_The_Columns_Height(string style, string items, string expected)
    {
        foreach (string height in (string[])["height:200px", "aspect-ratio:1"])
            AssertBoxes($"<div style='display:flex;flex-direction:column;width:200px;{height};{style}'>{items}</div>", $"0,0,200,200 {expected}");
    }

    private static void AssertBoxes(string markup, string expected)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, markup);
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        for (int layout = 1; layout <= 3; layout++)
        {
            page.Layout();

            var boxes = MarkupBoxes.InDocumentOrder(page.Block).Skip(1).Where(box => box.HtmlTag is not null).Select(PlaceOf);
            Assert.Equal((markup, layout, expected), (markup, layout, string.Join(" ", boxes)));
        }
    }

    /// <summary>Where the border box of <paramref name="box"/> is. An image has the rectangle that it has on the line in its block.</summary>
    private static string PlaceOf(CssBox box)
    {
        var place = box is CssBoxImage ? box.Rectangles.Values.Single() : new RectangleF(box.Location, box.Size);
        return $"{Rounded(place.X)},{Rounded(place.Y)},{Rounded(place.Width)},{Rounded(place.Height)}";
    }
}
