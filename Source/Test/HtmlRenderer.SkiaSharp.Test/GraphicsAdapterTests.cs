using SkiaSharp;
using TheArtOfDev.HtmlRenderer.Adapters;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;
using TheArtOfDev.HtmlRenderer.SkiaSharp.Adapters;

namespace HtmlRenderer.SkiaSharp.Test;

[TestClass]
public sealed class GraphicsAdapterTests
{
    [TestMethod]
    [DataRow(2, 4.5, 7, 4.5)]
    [DataRow(7, 4.5, 2, 4.5)]
    [DataRow(4.5, 2, 4.5, 7)]
    [DataRow(4.5, 7, 4.5, 2)]
    public void DrawLine_CoversBothEndPixels(double x1, double y1, double x2, double y2)
    {
        using var bitmap = new SKBitmap(10, 10);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var g = new GraphicsAdapter(canvas, new RRect(0, 0, 10, 10));
            g.DrawLine(g.GetPen(RColor.Black, 1, RDashStyle.Solid), x1, y1, x2, y2);
        }

        var horizontal = y1 == y2;
        for (var i = 0; i < 10; i++)
        {
            var pixel = horizontal ? bitmap.GetPixel(i, 4) : bitmap.GetPixel(4, i);
            Assert.AreEqual(i is >= 2 and <= 7 ? SKColors.Black : SKColors.White, pixel, $"pixel {i}");
        }
    }
}
