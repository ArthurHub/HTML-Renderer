using System.Text;
using SkiaSharp;
using TheArtOfDev.HtmlRenderer.SkiaSharp;

namespace HtmlRenderer.SkiaSharp.Test;

[TestClass]
[DoNotParallelize]
public sealed class TableBorderPixelTests
{
    private const string Cell = "<td style='background-color:#00ff00;color:#00ff00;border:1px solid #000'>cell</td>";

    [TestMethod]
    [DataRow("")]
    [DataRow(" cellspacing='0'")]
    public async Task CellsAtFractionalPositions_KeepTheirBackgroundInsideClosedBorders(string tableAttributes)
    {
        var html = new StringBuilder("<!DOCTYPE html><html><body style='margin:0'>");
        for (var i = 0; i < 10; i++)
        {
            html.Append(FormattableString.Invariant($"<div style='padding:{i * 0.1 + 0.05:0.00}px 0 0 {i * 0.13:0.00}px;font-size:{11 + i * 0.37:0.00}px'>"));
            html.Append($"<table><tr><td><table{tableAttributes}><tr>{Cell}{Cell}{Cell}</tr></table></td></tr></table>");
            html.Append($"<table{tableAttributes}><tr>{Cell}{Cell}</tr></table></div>");
        }
        html.Append("</body></html>");

        using var image = await HtmlRender.RenderToImageAsync(html.ToString(), new SKSizeI(10, 10), new SKSizeI(400, 2000), SKColors.White);
        using var bitmap = SKBitmap.FromImage(image);

        // Everything reachable from a corner without crossing a border pixel lies outside the cells, an open corner or a background past its border lets the fill reach the green
        var leak = FindGreenOutsideBorders(bitmap);
        Assert.IsNull(leak, $"Background outside of a cell border at {leak}");
    }

    private static SKPointI? FindGreenOutsideBorders(SKBitmap bitmap)
    {
        var visited = new bool[bitmap.Width, bitmap.Height];
        var pending = new Stack<SKPointI>();
        pending.Push(new SKPointI(bitmap.Width - 1, bitmap.Height - 1));
        while (pending.Count > 0)
        {
            var p = pending.Pop();
            if (p.X < 0 || p.Y < 0 || p.X >= bitmap.Width || p.Y >= bitmap.Height || visited[p.X, p.Y])
                continue;
            visited[p.X, p.Y] = true;

            var c = bitmap.GetPixel(p.X, p.Y);
            if (c.Red < 128 && c.Green < 128 && c.Blue < 128)
                continue;
            if (c.Green > 128 && c.Red < 128 && c.Blue < 128)
                return p;

            pending.Push(new SKPointI(p.X + 1, p.Y));
            pending.Push(new SKPointI(p.X - 1, p.Y));
            pending.Push(new SKPointI(p.X, p.Y + 1));
            pending.Push(new SKPointI(p.X, p.Y - 1));
        }
        return null;
    }
}
