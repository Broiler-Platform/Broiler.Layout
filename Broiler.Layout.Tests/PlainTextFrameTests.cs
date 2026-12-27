using System;
using System.IO;
using Broiler.Layout.IR;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A frame with a plain text file shows the text in a <c>&lt;pre&gt;</c>, by way of markup that the host parses.
/// </summary>
public sealed class PlainTextFrameTests
{
    /// <summary>
    /// A parser drops a line feed right after a <c>&lt;pre&gt;</c> tag (HTML §13.2.6.4.7), so one stands in front of the
    /// text (HTML §7.5.4). Without it, a file that begins with an empty line lost that line.
    /// </summary>
    [Theory]
    [InlineData("\nfirst", "\n\nfirst")]
    [InlineData("\r\nfirst", "\n\r\nfirst")]
    [InlineData("first\n", "\nfirst\n")]
    [InlineData("a < b", "\na &lt; b")]
    [InlineData("", "\n")]
    public void The_Text_Begins_After_The_Line_Feed_That_The_Parser_Drops(string text, string content)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "text.txt"), text);

            var page = new Uri(Path.Combine(directory.FullName, "page.html"));
            var frame = DataUrlTests.Embedded("iframe", new() { ["src"] = "text.txt" }, page);

            Assert.EndsWith($"<body><pre>{content}</pre></body></html>", frame.EmbeddedDocumentHtml);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
