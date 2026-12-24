using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// What a clamped block keeps, and how tall it is: everything up to the last of its lines, and nothing that comes after it
/// (CSS Overflow 4 §5). <see cref="LineClampTests"/> has when a block is clamped, and where the ellipsis goes.
/// </summary>
/// <remarks>
/// <para>
/// A clamped block was as tall as if the links, images and inline-blocks after its last line were still there, and showed
/// the lines up to them. And it counted lines that are none: a <c>&lt;br&gt;</c> at the end of a line was one more, and so
/// was a block without any text.
/// </para>
/// <para>
/// The blocks are 60px wide, their lines are 16px tall, and all characters are 8px wide, so two words of two letters are
/// on each line, with room for the ellipsis. The numbers are those of Chromium 159 for the same markup. Each page is laid
/// out twice, and is the same both times.
/// </para>
/// </remarks>
public sealed class LineClampContentTests
{
    /// <summary>The heights of the block when it is clamped to one, two and three lines.</summary>
    [Theory]
    [InlineData("aa bb cc dd ee ff gg", "16 32 48")]
    [InlineData("aa bb cc dd <i>ee ff</i> gg", "16 32 48")]
    [InlineData("aa bb cc dd ee ff <i>gg</i>", "16 32 48")]
    [InlineData("<i>aa</i> <i>bb</i> <b>cc <i>dd</i></b> <i>ee</i> ff <i>gg</i>", "16 32 48")]
    [InlineData("aa bb cc dd ee ff <b style='display:inline-block;height:30px'>gg</b>", "16 32 48")]
    [InlineData("aa bb <b style='display:inline-block;height:30px;vertical-align:top'>cc</b> dd ee ff gg", "16 46 62")]
    [InlineData("aa bb cc dd ee ff <img src='16x30'/> gg", "16 32 48")]
    [InlineData("aa <img src='16x30' style='margin:3px 0 5px;vertical-align:top'/> cc dd ee ff gg", "38 54 70")]
    [InlineData("aa bb cc dd ee ff <b style='position:absolute'>x</b> gg", "16 32 48")]
    [InlineData("aa bb cc dd ee ff gg<div style='position:absolute;height:90px'>x</div>", "16 32 48")]
    [InlineData("aa bb <i style='position:relative;top:5px'>cc dd</i> ee ff gg", "16 32 48")]
    [InlineData("aa " + Tall + " cc dd ee ff gg", "30 46 62")]
    [InlineData("aa <i style='position:relative;top:5px'>" + Tall + "</i> cc dd ee ff gg", "30 46 62")]
    [InlineData("aa <i style='position:relative;top:-5px'>" + Tall + "</i> cc dd ee ff gg", "30 46 62")]
    [InlineData("<div style='position:relative;top:5px'>aa " + Tall + " cc dd ee ff gg</div>", "30 46 62")]
    [InlineData("<div style='position:relative;top:5px'>aa <i style='position:relative;top:5px'>" + Tall + "</i> cc dd ee ff gg</div>", "30 46 62")]
    [InlineData("<div style='position:relative;top:5px'><div>aa bb</div><div>cc dd ee ff gg</div></div>", "16 32 48")]
    [InlineData("<div style='position:relative;top:-50px'><div style='position:relative;top:9px'>aa bb</div><div>cc dd ee ff gg</div></div>", "16 32 48")]
    [InlineData("<div>aa bb cc dd <i>ee</i> ff</div><div><i>gg</i> hh</div>", "16 32 48")]
    [InlineData("<div style='padding:5px 0 7px'>aa bb cc dd <i>ee ff</i> gg</div>hh", "28 44 60")]
    [InlineData("<div style='margin:5px 0 7px'>aa bb cc dd <i>ee ff</i> gg</div>hh", "21 37 53")]
    [InlineData("<div style='min-height:40px'>aa bb cc dd <i>ee ff</i> gg</div>hh", "40 40 48")]
    [InlineData("<div style='height:70px'>aa bb cc dd <i>ee ff</i> gg</div>hh", "70 70 70")]
    public void A_Clamped_Block_Is_As_Tall_As_The_Lines_It_Keeps(string content, string heights) => AssertHeights(heights, content);

    /// <summary>
    /// The ellipsis leaves its line as tall as it is, also where it takes the place of the image that made it so, and where
    /// its font, which is that of the clamped block, is larger than that of the line.
    /// </summary>
    [Theory]
    [InlineData("aa bb <img src='12x30' style='margin:3px 0 5px;vertical-align:top'/> cc dd ee ff gg", "38 54 70")]
    [InlineData("<div style='font-size:8px;line-height:10px'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq rr ss tt</div>", "10 20 30")]
    public void The_Ellipsis_Does_Not_Change_The_Height_Of_Its_Line(string content, string heights) => AssertHeights(heights, content);

    /// <summary>
    /// A height that goes by the content, and a limit of the height that does, goes by the lines that are left: that of the
    /// clamped block, also as an item of a flex column, and that of a block in it.
    /// </summary>
    [Theory]
    [InlineData("height:fit-content")]
    [InlineData("height:max-content")]
    [InlineData("min-height:fit-content")]
    [InlineData("min-height:min-content")]
    [InlineData("max-height:fit-content")]
    [InlineData("max-height:max-content")]
    public void A_Height_By_The_Content_Goes_By_The_Lines_That_Are_Left(string height)
    {
        const string text = "aa bb cc dd ee ff gg";
        string clamp = $"{LegacyBox};-webkit-line-clamp:2;width:60px";

        foreach (string markup in (string[])[
            $"<div id='x' style='{clamp};{height}'>{text}</div>",
            $"<div id='x' style='{clamp}'><div style='{height}'>{text}</div></div>",
            $"<div style='display:flex;flex-direction:column'><div id='x' style='{clamp};{height}'>{text}</div></div>"])
        {
            var page = new LayoutTestPage("300px");
            MarkupBoxes.Add(page.Block, markup);

            for (int layout = 1; layout <= 2; layout++)
            {
                page.Layout();
                Assert.Equal((markup, layout, 32f), (markup, layout, Marked(page.Block).Size.Height));
            }
        }
    }

    /// <summary>
    /// A clamped block does not contain its floats, whether they are beside its lines or after them, and whether anything is
    /// cut off or not: the last two are on a single line, or have none.
    /// </summary>
    [Theory]
    [InlineData("<s style='float:left;width:8px;height:90px'/>aa bb cc dd ee ff gg", "16 32 48")]
    [InlineData("aa bb cc dd ee ff <s style='float:left;width:8px;height:90px'/>gg", "16 32 48")]
    [InlineData("<div>aa bb</div><s style='float:left;width:8px;height:90px'/><div>cc dd ee ff gg</div>", "16 32 48")]
    [InlineData("<s style='float:left;width:30px;height:20px'/>aaaaaa bb cc dd ee", "36 52 68")]
    [InlineData("aa <s style='float:left;width:8px;height:90px'/>", "16 16 16")]
    [InlineData("<s style='float:left;width:8px;height:90px'/>", "0 0 0")]
    public void A_Clamped_Block_Does_Not_Contain_Its_Floats(string content, string heights) => AssertHeights(heights, content);

    /// <summary>
    /// What is before the last line stays, with its height, also without a line of its own. A block without any text took
    /// one, and was then gone itself.
    /// </summary>
    [Theory]
    [InlineData("<div style='height:10px'/>aa bb cc dd ee ff gg", "26 42 58")]
    [InlineData("<div>aa</div><div style='height:10px'/><div>bb</div><div style='height:10px'/><div>cc</div><div>dd</div>", "16 42 68")]
    [InlineData("<div/><div>aa bb cc</div><div/><div>dd ee</div><div>ff</div>", "16 32 48")]
    [InlineData("<div><i/></div>aa bb cc dd ee ff gg", "16 32 48")]
    [InlineData("<div><b style='position:absolute'>x</b></div>aa bb cc dd ee ff gg", "16 32 48")]
    [InlineData("<div style='padding:5px'/>aa bb cc dd ee ff gg", "26 42 58")]
    [InlineData("<div style='font-size:0;line-height:0'><b style='display:inline-block'/></div>aa bb cc dd ee ff gg", "0 16 32")]
    public void What_Is_Before_The_Last_Line_Stays(string content, string heights)
    {
        AssertHeights(heights, content);
        Assert.False(Clamped(3, content).Boxes.First(box => box.HtmlTag != null).ClampedAway);
    }

    /// <summary>
    /// An empty inline box is on a line if it has a margin, padding or a border at its sides, and on none otherwise
    /// (CSS 2.1 §9.4.2). The first makes a line of 16px, and is the one that a clamp to one line leaves.
    /// </summary>
    [Theory]
    [InlineData("<div><b style='margin-right:3px'/></div><div style='padding-top:5px'>aa bb cc dd ee ff gg</div>", "16 37 53")]
    [InlineData("<div><b style='padding-left:3px'><i/></b></div><div style='padding-top:5px'>aa bb cc dd ee ff gg</div>", "16 37 53")]
    [InlineData("<div><b style='margin:3px 0'/></div><div style='padding-top:5px'>aa bb cc dd ee ff gg</div>", "21 37 53")]
    public void An_Empty_Inline_Box_Makes_A_Line_With_Something_At_Its_Sides(string content, string heights) => AssertHeights(heights, content);

    /// <summary>
    /// The three words in the middle are on two lines in a block of their own, which the clamp neither counts nor cuts off
    /// (CSS Overflow 4 §5.3). It counted them, and with one line left for the block, the second of the two was gone.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden")]
    [InlineData("overflow:auto")]
    [InlineData("display:flow-root")]
    [InlineData("display:flex")]
    [InlineData("display:grid")]
    [InlineData("column-count:1")]
    [InlineData("column-width:60px")]
    [InlineData("display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3")]
    public void A_Block_Of_Its_Own_Keeps_Its_Lines(string style) =>
        AssertHeights("16 64 80", $"<div>aa bb</div><div style='{style}'><div>cc dd ee</div></div><div>ff gg hh ii jj</div>");

    /// <summary>So does a fieldset, and a table.</summary>
    [Theory]
    [InlineData("<div>aa bb</div><fieldset style='display:block'>cc dd ee</fieldset><div>ff gg hh ii jj</div>", "16 64 80")]
    [InlineData("<div>aa bb</div><u style='display:table'><i style='display:table-row'><b style='display:table-cell'>cc</b></i><i style='display:table-row'><b style='display:table-cell'>dd</b></i></u><div>ff gg hh ii jj</div>", "16 64 80")]
    public void Other_Boxes_Of_Their_Own_Keep_Their_Lines(string content, string heights) => AssertHeights(heights, content);

    /// <summary>A block of its own contains its float, and stays as tall as that, in a clamped one as well.</summary>
    [Fact]
    public void A_Block_Of_Its_Own_Keeps_Its_Height()
    {
        var clamp = Clamped(2, "<div>aa</div><div id='x' style='overflow:hidden'><s style='float:left;width:8px;height:30px'/>bb</div><div>cc</div><div>dd</div>");

        Assert.Equal((30f, 62f), (Marked(clamp).Size.Height, clamp.Size.Height));
    }

    /// <summary>
    /// A block in the clamped one keeps its height as well if it ends with a block without any text, and that is on its lines.
    /// </summary>
    [Fact]
    public void A_Block_Before_The_Last_Line_Keeps_A_Block_At_Its_End()
    {
        var clamp = Clamped(2, "<div id='x'><b>aa<div style='height:10px'/></b></div><div>bb cc dd ee ff gg</div>");

        Assert.Equal((26f, 42f), (Marked(clamp).Size.Height, clamp.Size.Height));
    }

    /// <summary>What a clamp in the block has cut off stays so: its second line, and the block after it.</summary>
    [Fact]
    public void A_Clamp_In_A_Clamp_Keeps_What_It_Has_Cut_Off()
    {
        var clamp = Clamped(3, $"<div>aa</div><div style='{LegacyBox};-webkit-line-clamp:1'><div>bb cc dd</div><div id='x'>ee</div></div><div>ff</div><div>gg</div><div>hh</div>");

        Assert.Equal(("aa | bb cc … | ff | gg …", 64f, true), (Shown(clamp), clamp.Size.Height, IsGone(Marked(clamp), clamp)));
    }

    /// <summary>
    /// An image with <c>display: block</c> is on no line, but as tall as it is: 30px. Broiler.HTML puts an anonymous block
    /// around it, in which it is on one.
    /// </summary>
    [Fact]
    public void A_Block_Level_Image_Is_No_Line() =>
        AssertHeights("16 62 78", "<div>aa bb</div><img src='16x30'/><div>ff gg hh ii jj</div>", box => box.IsBlockLevel = true);

    /// <summary>
    /// The lines that are left of a block clamped to two, apart by bars. A <c>&lt;br&gt;</c> ends a line, and makes an empty
    /// one only where there is nothing to end. It was a line either way: of the first text, only "aa" was left, and the
    /// ellipsis was above the page. The text around the <c>&lt;br&gt;</c>s is in anonymous blocks, and in the second page,
    /// as in a flex item, on lines that are laid out in one pass.
    /// </summary>
    [Theory]
    [InlineData("aa<br>bb<br>cc<br>dd", "aa | bb …")]
    [InlineData("aa bb cc<br>dd<br>ee", "aa bb | cc …")]
    [InlineData("<i>aa</i><br><i>bb</i> cc<br><i>dd</i>", "aa | bb cc …")]
    [InlineData("aa<br>" + EmptyLine + "bb<br>cc", "aa | …")]
    [InlineData(EmptyLine + "aa bb cc", "| aa bb …")]
    [InlineData("aa<br>bb", "aa | bb")]
    [InlineData("aa<br>bb<br>", "aa | bb")]
    public void A_Br_Only_Ends_Its_Line(string content, string lines)
    {
        var onePass = new InlineTestBlock(content.Replace("<br>", "<br/>"), $"{LegacyBox};-webkit-line-clamp:2;line-height:16px", width: 60, BlockBrs);

        foreach (var clamp in (CssBox[])[Clamped(2, content), onePass.Block])
        {
            Assert.Equal((lines, 32), (Shown(clamp), clamp.Size.Height));

            var ellipsis = Lines(clamp).SelectMany(line => line.Words).LastOrDefault(word => word.Text == "…");
            Assert.Equal(lines.EndsWith('…') ? 16 : null, ellipsis?.Top);
        }

        static void BlockBrs(InlineTestBlock page)
        {
            foreach (var br in MarkupBoxes.InDocumentOrder(page.Block).Where(box => box.IsBrElement))
                br.Display = CssConstants.Block;
        }
    }

    /// <summary>
    /// The ellipsis is on an empty line where text would be, below the lines above it: 40px down in lines of 20px, and 2px
    /// for the half of its leading. The line may be in a block in the clamped one, and that have an offset, which leaves its
    /// height as it is.
    /// </summary>
    [Theory]
    [InlineData("aa<br/><br/><br/>bb", 42)]
    [InlineData("aa bb cc<br/><br/>dd", 42)]
    [InlineData("<br/><br/><br/>aa", 42)]
    [InlineData("<p style='display:block'>aa<br/><br/><br/>bb</p>", 42)]
    public void The_Ellipsis_On_An_Empty_Line_Is_Where_Text_Would_Be(string content, double top)
    {
        var clamp = new InlineTestBlock(content, $"{LegacyBox};-webkit-line-clamp:3;position:relative;top:9px", width: 60, page =>
        {
            foreach (var br in MarkupBoxes.InDocumentOrder(page.Block).Where(box => box.IsBrElement))
            {
                int before = br.ParentBox!.Boxes.IndexOf(br) - 1;
                br.Display = CssConstants.Block;
                br.Height = before < 0 || br.ParentBox.Boxes[before].IsBrElement ? ".95em" : CssConstants.Auto;
            }
        }).Block;

        Assert.Equal((60, top), (clamp.Size.Height, Lines(clamp).Last().Words[^1].Top));
    }

    /// <summary>
    /// Without an ellipsis, as <c>max-lines</c> alone leaves it, the block ends with the empty line as well.
    /// </summary>
    [Fact]
    public void An_Empty_Last_Line_Is_As_Tall_As_Any()
    {
        foreach (string clamp in (string[])["max-lines:2", "line-clamp:2"])
        {
            var page = new LayoutTestPage("60px");
            var box = MarkupBoxes.Add(page.Block, $"<div style='overflow:hidden;{clamp}'><div>aa<br>{EmptyLine}bb</div><div>cc</div></div>");
            page.Layout();
            Assert.Equal((clamp, 32f), (clamp, box.Size.Height));
        }
    }

    /// <summary>
    /// Text that is on two lines is clamped to two if a line or a block comes after it, whether that has anything in it or
    /// not, but not by what is not in the flow.
    /// </summary>
    [Theory]
    [InlineData("", "aa bb | cc")]
    [InlineData(" ", "aa bb | cc")]
    [InlineData("<div style='display:none'>dd</div>", "aa bb | cc")]
    [InlineData("<s style='float:left;width:9px;height:9px'/>", "aa bb | cc")]
    [InlineData("<div style='position:absolute'>dd</div>", "aa bb | cc")]
    [InlineData("<b style='position:absolute'>dd</b>", "aa bb | cc")]
    [InlineData("<div/>", "aa bb | cc …")]
    [InlineData("<div style='height:9px'/>", "aa bb | cc …")]
    [InlineData("<div style='display:flex'/>", "aa bb | cc …")]
    [InlineData("<div style='overflow:hidden'>dd</div>", "aa bb | cc …")]
    [InlineData(EmptyLine, "aa bb | cc …")]
    [InlineData("<div>dd</div>", "aa bb | cc …")]
    public void Only_What_Comes_After_The_Last_Line_Makes_A_Clamp(string after, string lines)
    {
        var clamp = Clamped(2, "<div>aa bb cc</div>" + after);

        Assert.Equal((lines, 32), (Shown(clamp), clamp.Size.Height));
    }

    /// <summary>
    /// Boxes that paint themselves are gone after the last line, too: an image, an inline-block and a float on a line that is
    /// not left, and a block after it. They stay before it.
    /// </summary>
    [Theory]
    [InlineData("<img id='x' src='16x9'/>")]
    [InlineData("<b id='x' style='display:inline-block'>xx</b>")]
    [InlineData("<b id='x' style='display:inline-flex'>xx</b>")]
    [InlineData("<canvas id='x' width='9' height='9'/>")]
    [InlineData("<i><b id='x' style='display:inline-block'>xx</b></i>")]
    [InlineData("<s id='x' style='float:left;width:8px;height:9px'/>")]
    [InlineData("<div id='x' style='height:9px'/>")]
    [InlineData("<div id='x' style='overflow:hidden'>xx</div>")]
    [InlineData("<div><s id='x' style='float:left;width:8px;height:9px'/></div>")]
    public void What_Comes_After_The_Last_Line_Is_Not_Drawn(string box)
    {
        Assert.Equal((true, false), (IsGone($"aa bb cc {box} dd ee"), IsGone($"{box} aa bb cc dd ee")));

        static bool IsGone(string content)
        {
            var clamp = Clamped(1, content);
            return LineClampContentTests.IsGone(Marked(clamp), clamp);
        }
    }

    /// <summary>
    /// In another width, other lines are left. A box that was gone once stayed so: in a window made wide again, the second
    /// block was missing, with the inline-block in it.
    /// </summary>
    [Fact]
    public void What_Was_Gone_Is_Back_When_There_Is_Room_For_It()
    {
        var page = new LayoutTestPage("60px");
        var clamp = MarkupBoxes.Add(page.Block, $"<div style='{LegacyBox};-webkit-line-clamp:2'><div>aa bb cc dd ee</div><div>ff <b style='display:inline-block'>gg</b></div></div>");

        foreach (var (width, lines, isGone) in new[] { ("60px", "aa bb | cc dd …", true), ("300px", "aa bb cc dd ee | ff", false), ("60px", "aa bb | cc dd …", true) })
        {
            page.Block.Width = width;
            page.Layout();
            Assert.Equal((width, lines, isGone), (width, Shown(clamp), IsGone(MarkupBoxes.Find(clamp, "b"), clamp)));
        }
    }

    /// <summary>
    /// The clamp is the same in whatever lays the block out. An item of a flex column with a width of its own goes the way of
    /// an inline-block, where no clamp was applied: a card with a clamped text in it showed all of that.
    /// </summary>
    [Theory]
    [InlineData("<div style='display:flex'>CLAMP</div>")]
    [InlineData("<div style='display:flex;flex-direction:column'>CLAMP</div>")]
    [InlineData("<div style='display:flex;flex-direction:column;align-items:flex-start'>CLAMP</div>")]
    [InlineData("<div style='display:grid'>CLAMP</div>")]
    [InlineData("<div style='float:left'>CLAMP</div>")]
    [InlineData("<div>CLAMP</div>", "-webkit-inline-box")]
    public void A_Block_Is_Clamped_Whatever_It_Is_In(string container, string display = "-webkit-box")
    {
        const string tall = "<s style='float:left;width:8px;height:90px'/>";
        (string, int)[] pages = [("aa bb cc dd ee <i>ff gg</i>", 32), ("aa<br>bb<br>cc", 32), ("<div>aa bb</div><div>cc dd</div><div>ee</div>", 32), ("<b style='vertical-align:16px'>aa</b><br><br>bb", 48), ($"{tall}aa bb cc dd ee", 32), ($"aa {tall}", 16), ($"<div>aa</div>{tall}", 16)];

        foreach (var (content, height) in pages)
        {
            var page = new LayoutTestPage("300px");
            MarkupBoxes.Add(page.Block, container.Replace("CLAMP",
                $"<div id='x' style='{LegacyBox.Replace("-webkit-box;", display + ";")};-webkit-line-clamp:2;width:60px'>{content}</div>"));

            for (int layout = 1; layout <= 2; layout++)
            {
                page.Layout();
                Assert.Equal((content, layout, height), (content, layout, Marked(page.Block).Size.Height));
            }
        }
    }

    private const string LegacyBox = "display:-webkit-box;-webkit-box-orient:vertical;overflow:hidden";

    /// <summary>An inline-block that is taller than a line.</summary>
    private const string Tall = "<b style='display:inline-block;height:30px;vertical-align:top'>bb</b>";

    /// <summary>A <c>&lt;br&gt;</c> that makes an empty line has this height from Broiler.HTML.</summary>
    private const string EmptyLine = "<br style='height:.95em'/>";

    private static void AssertHeights(string heights, string content, Action<CssBoxImage>? prepare = null) =>
        Assert.Equal(heights, string.Join(' ', Enumerable.Range(1, 3).Select(lines => LayoutTestPage.Rounded(Clamped(lines, content, prepare).Size.Height))));

    /// <summary>
    /// A block of 60px that is clamped to <paramref name="lines"/>, laid out twice, with what markup cannot say about the
    /// images in it.
    /// </summary>
    private static CssBox Clamped(int lines, string content, Action<CssBoxImage>? prepare = null)
    {
        var page = new LayoutTestPage("300px", scalesFont: true);
        var box = MarkupBoxes.Add(page.Block, $"<div style='{LegacyBox};-webkit-line-clamp:{lines};width:60px'>{content}</div>");

        foreach (var image in MarkupBoxes.InDocumentOrder(box).OfType<CssBoxImage>())
            prepare?.Invoke(image);

        page.Layout();
        string first = $"{Shown(box)} {box.Size.Height}";
        page.Layout();
        Assert.Equal(first, $"{Shown(box)} {box.Size.Height}");
        return box;
    }

    /// <summary>The box that the markup gives the id <c>x</c>.</summary>
    private static CssBox Marked(CssBox box) => MarkupBoxes.InDocumentOrder(box).Single(b => b.HtmlTag?.TryGetAttribute("id") == "x");

    /// <summary>Whether <paramref name="box"/> is not drawn, nor a box around it in <paramref name="clamp"/>.</summary>
    private static bool IsGone(CssBox box, CssBox clamp) => box != clamp && (box.ClampedAway || IsGone(box.ParentBox!, clamp));

    /// <summary>The lines of the blocks in <paramref name="box"/> that are drawn, in order.</summary>
    private static IEnumerable<CssLineBox> Lines(CssBox box) =>
        box.ClampedAway || box.Display == CssConstants.None || box.IsInline || CssBoxHelper.IsOutOfFlowPositioned(box) ? []
            : box.LineBoxes.Concat(box.Boxes.SelectMany(Lines));

    /// <summary>What is on them, the lines apart by bars, without those of a <c>&lt;br&gt;</c> that ends a line.</summary>
    private static string Shown(CssBox box) => string.Join(" | ", Lines(box)
        .Where(line => line.Words.Count > 0 || line.Rectangles.Count > 0 || line.OwnerBox.IsBrElement && line.OwnerBox.Size.Height > 0 || line.FlowBottom > line.FlowTop)
        .Select(line => string.Join(' ', line.Words.Where(word => !word.IsSpaces).Select(word => word.Text)))).Replace("|  |", "| |").TrimStart(' ');
}
