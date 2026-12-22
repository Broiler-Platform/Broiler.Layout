namespace Broiler.Layout.Tests;

/// <summary>
/// What a box adds to the min-content width of the box around it is its outer width, its side margins
/// included (CSS Sizing 3 §5.2).
/// </summary>
/// <remarks>
/// The minimum counted the borders and padding around a word or a block with a width of its own, but not
/// the margins: a float around a 130px block with <c>margin: 0 20px</c> was 130px wide in a 100px block,
/// and the block ran out of it. Each page here is 100px wide, and every width is Chromium's.
/// </remarks>
public sealed class MinContentMarginTests
{
    private static float Width(string markup, string id = "x")
    {
        var page = new LayoutTestPage("100px");
        page.Add(markup);
        page.Layout();
        return page[id].Size.Width;
    }

    /// <summary>
    /// Every box that is as wide as its content has room for the block in it with its margins. All were
    /// 130px wide.
    /// </summary>
    [Theory]
    [InlineData("<div id='x' style='float:left'><div style='width:130px;height:10px;margin:0 20px'/></div>")]
    [InlineData("<div id='x' style='width:fit-content'><div style='width:130px;height:10px;margin:0 20px'/></div>")]
    [InlineData("<div id='x' style='width:min-content'><div style='width:130px;height:10px;margin:0 20px'/></div>")]
    [InlineData("<div id='x' style='position:absolute'><div style='width:130px;height:10px;margin:0 20px'/></div>")]
    [InlineData("<div id='x' style='display:inline-block'><div style='width:130px;height:10px;margin:0 20px'/></div>")]
    [InlineData("<table><tr><td id='x'><div style='width:130px;height:10px;margin:0 20px'/></td></tr></table>")]
    [InlineData("<table id='x'><tr><td><div style='width:130px;height:10px;margin:0 20px'/></td></tr></table>")]
    [InlineData("<div style='display:flex'><div id='x'><div style='width:130px;height:10px;margin:0 20px'/></div></div>")]
    public void A_Box_Has_Room_For_The_Margins_Of_The_Block_In_It(string markup) =>
        Assert.Equal(170, Width(markup), 1);

    /// <summary>Words are as far from the sides of the box as the margins, borders and padding around them say.</summary>
    [Theory]
    [InlineData("<div style='margin:0 20px'>wwwwwwwwwwww</div>", 136)]
    [InlineData("<div style='margin:0 20px'>ww wwwwwwwwwwww www</div>", 136)]
    [InlineData("<div style='margin:0 0 0 20px'>wwwwwwwwwwww</div>", 116)]
    [InlineData("<div style='margin:0 20px;padding:0 5px;border-left-width:3px;border-left-style:solid'>wwwwwwwwwwww</div>", 149)]
    [InlineData("<div style='margin:0 10px'><div style='margin:0 20px'>wwwwwwwwwwww</div></div>", 156)]
    [InlineData("<div style='margin:0 10px'><div style='margin:0 20px'><div style='width:130px'/></div></div>", 190)]
    [InlineData("<div style='margin:0 10px;padding:0 5px'><div style='margin:0 20px'><div style='width:130px'/></div></div>", 200)]
    [InlineData("<div style='margin:0 10px'><div style='float:left;margin:0 20px'>wwwwwwwwwwww</div></div>", 156)]
    [InlineData("<div style='margin:0 60px'/>", 120)]
    public void The_Margins_Of_Nested_Blocks_Add_Up(string content, float width) =>
        Assert.Equal(width, Width($"<div id='x' style='float:left'>{content}</div>"), 1);

    /// <summary>
    /// Blocks one above another have margins of their own: 100px with 20px on either side need more than
    /// 130px with none, and 150px with none more than that.
    /// </summary>
    [Theory]
    [InlineData("<div style='width:130px'/><div style='width:100px;margin:0 20px'/>", 140)]
    [InlineData("<div style='width:100px;margin:0 20px'/><div style='width:150px'/>", 150)]
    [InlineData("<div style='margin:0 20px'>wwwwwwwwwwww</div><div>wwwwwwwwwwwwww</div>", 136)]
    [InlineData("<div style='margin:0 20px'>ww</div><div>wwwwwwwwwwwwww</div>", 112)]
    public void The_Margins_Of_Stacked_Blocks_Do_Not(string content, float width) =>
        Assert.Equal(width, Width($"<div id='x' style='float:left'>{content}</div>"), 1);

    /// <summary>
    /// A negative margin takes room off, down to nothing: with one of 20px on either side, a 130px block
    /// needs 90px. The box was 100px wide, as wide as it had room for before 130px.
    /// </summary>
    [Theory]
    [InlineData("<div style='margin:0 -20px'><div style='width:130px'/></div>", 90)]
    [InlineData("<div style='margin:0 -20px'>wwwwwwwwwwwwwwww</div>", 88)]
    [InlineData("<div style='margin:0 -20px 0 30px'><div style='width:130px'/></div>", 140)]
    [InlineData("<div style='margin:0 40px'><div style='margin:0 -20px'><div style='width:130px'/></div></div>", 170)]
    [InlineData("<div style='width:130px;margin:0 -80px'/>", 0)]
    [InlineData("<div style='width:130px;margin:0 -80px'/><div>ww</div>", 16)]
    public void A_Negative_Margin_Takes_Room_Off(string content, float width)
    {
        Assert.Equal(width, Width($"<div id='x' style='float:left'>{content}</div>"), 1);
        Assert.Equal(width, Width($"<table><tr><td id='x'>{content}</td></tr></table>"), 1);
    }

    /// <summary>
    /// <c>auto</c> margins count as zero, and so do percentages, which are of the width being measured
    /// (§5.2.1).
    /// </summary>
    [Theory]
    [InlineData("0 auto", 130)]
    [InlineData("0 20px 0 auto", 150)]
    [InlineData("0 10%", 130)]
    [InlineData("0 20px 0 10%", 150)]
    public void Auto_And_Percentage_Margins_Count_As_Zero(string margin, float width) =>
        Assert.Equal(width, Width($"<div id='x' style='float:left'><div style='width:130px;margin:{margin}'/></div>"), 1);

    /// <summary>
    /// Each cell of a row counts the margins in it, and the margins around a row count once: around two
    /// cells that need 80px each, a 20px margin on either side makes 200px, not 240px.
    /// </summary>
    [Fact]
    public void Cells_Count_Their_Own_Margins_And_Those_Around_A_Row_Count_Once()
    {
        const string table = "<table id='t'><tr>"
            + "<td id='a'><div style='width:60px;margin:0 10px'/></td>"
            + "<td id='b'><div style='margin:0 -8px 0 24px'>wwwwwwww</div></td>"
            + "</tr></table>";

        Assert.Equal(80, Width(table, "a"), 1);
        Assert.Equal(80, Width(table, "b"), 1);
        Assert.Equal(160, Width(table, "t"), 1);
        Assert.Equal(200, Width($"<div id='x' style='float:left'><div style='margin:0 20px'>{table}</div></div>"), 1);
    }

    /// <summary>
    /// What is out of the flow or not displayed adds nothing, whatever its margins.
    /// </summary>
    [Theory]
    [InlineData("position:absolute")]
    [InlineData("position:fixed")]
    [InlineData("display:none")]
    public void Control_A_Box_Out_Of_The_Flow_Adds_Nothing(string style) =>
        Assert.Equal(16, Width($"<div id='x' style='float:left'><div>ww</div><div style='width:130px;margin:0 20px;{style}'/></div>"), 1);
}
