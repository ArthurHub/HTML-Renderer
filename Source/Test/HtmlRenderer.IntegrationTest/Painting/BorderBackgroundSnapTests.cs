using System.Linq;
using HtmlRenderer.IntegrationTest.TestSupport;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;
using TheArtOfDev.HtmlRenderer.Core;

namespace HtmlRenderer.IntegrationTest.Painting;

[DoNotParallelize]
[TestClass]
public sealed class BorderBackgroundSnapTests
{
    private static readonly RColor Fill = RColor.FromArgb(10, 20, 30);
    private static readonly RColor Border = RColor.FromArgb(1, 2, 3);

    [TestMethod]
    [Spec("css-backgrounds-3", "#background-color")]
    [Spec("css-backgrounds-3", "#border-style")]
    [DataRow(0.0, 0.0, 40.0, 20.0)]
    [DataRow(5.6, 10.4, 40.3, 20.7)]
    [DataRow(0.5, 0.5, 40.5, 20.5)]
    [DataRow(0.37, 0.51, 46.63, 21.51)]
    [DataRow(0.63, 0.49, 46.37, 19.49)]
    public void SolidBorderAtFractionalPosition_EnclosesTheBackgroundOnWholePixels(double left, double top, double width, double height)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(FormattableString.Invariant(
            $"<div id='b' style='margin:{top}px 0 0 {left}px;width:{width}px;height:{height}px;padding:0;border:1px solid rgb(1,2,3);background-color:rgb(10,20,30)'></div>")));
        var box = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, box);
        var fill = g.Log.OfType<RecordingGraphics.DrawRectCall>().Single(r => r.Color == Fill);
        var edges = g.Log.OfType<RecordingGraphics.DrawRectCall>().Where(r => r.Color == Border).ToList();

        // The background covers the border box, rounded to whole pixels
        Assert.AreEqual(Math.Floor(box.Location.X + .5), fill.X);
        Assert.AreEqual(Math.Floor(box.Location.Y + .5), fill.Y);
        Assert.AreEqual(Math.Floor(box.ActualRight + .5), fill.X + fill.Width);
        Assert.AreEqual(Math.Floor(box.ActualBottom + .5), fill.Y + fill.Height);

        // Each 1px border fills the outermost pixel row or column of the background, the top and bottom ones take the corners
        var right = fill.X + fill.Width;
        var bottom = fill.Y + fill.Height;
        Assert.AreEqual(4, edges.Count);
        CollectionAssert.Contains(edges, new RecordingGraphics.DrawRectCall(Border, fill.X, fill.Y, fill.Width, 1));
        CollectionAssert.Contains(edges, new RecordingGraphics.DrawRectCall(Border, fill.X, bottom - 1, fill.Width, 1));
        CollectionAssert.Contains(edges, new RecordingGraphics.DrawRectCall(Border, fill.X, fill.Y + 1, 1, fill.Height - 2));
        CollectionAssert.Contains(edges, new RecordingGraphics.DrawRectCall(Border, right - 1, fill.Y + 1, 1, fill.Height - 2));
    }

    [TestMethod]
    [Spec("css-backgrounds-3", "#border-color")]
    [DataRow("border:4px solid rgba(0,0,0,0.5)")]
    [DataRow("border:4px solid rgba(0,0,0,0.5);border-top:none")]
    [DataRow("border:3px solid rgba(0,0,0,0.5);border-bottom-width:6px;border-left-color:rgba(255,0,0,0.5)")]
    [DataRow("border:4px solid rgba(0,0,0,0.5);border-top-left-radius:10px")]
    public void TranslucentBorder_PaintsEveryCornerOnce(string border)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap($"<div id='b' style='width:40px;height:20px;{border}'></div>"));

        var g = PaintHarness.PaintBox(container, PaintHarness.FindById(root, "b")!);
        var edges = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();

        for (var i = 0; i < edges.Count; i++)
        for (var j = i + 1; j < edges.Count; j++)
        {
            var a = edges[i];
            var b = edges[j];
            var overlaps = a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
            Assert.IsFalse(overlaps, $"{a} overlaps {b}");
        }
        // The rounded corner turns the top and left borders into paths, RecordingGraphics doesn't log those
        Assert.AreEqual(border.Contains("border-top:none") ? 3 : border.Contains("radius") ? 2 : 4, edges.Count);
    }

    [TestMethod]
    [Spec("css-backgrounds-3", "#border-style")]
    [DataRow(10.1)]
    [DataRow(10.5)]
    [DataRow(10.9)]
    public void HairlineBorderAtFractionalPosition_KeepsOnePixel(double left)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(FormattableString.Invariant(
            $"<div id='b' style='margin-left:{left}px;width:0;height:20px;border-left:0.5px solid rgb(1,2,3)'></div>")));
        var box = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, box);
        var edge = g.Log.OfType<RecordingGraphics.DrawRectCall>().Single(r => r.Color == Border);

        Assert.AreEqual(Math.Floor(box.Location.X + .5), edge.X);
    }

    [TestMethod]
    [Spec("css-backgrounds-3", "#border-style")]
    [DataRow(0.3, 0.3)]
    [DataRow(0.6, 0.6)]
    [DataRow(0.5, 0.9)]
    public void ImageAtFractionalPosition_StartsRightInsideItsBorder(double left, double top)
    {
        var container = new HtmlContainerInt(new MockAdapter())
        {
            MaxSize = new RSize(1000, 4000),
            Location = RPoint.Empty,
            PageSize = new RSize(1000, 4000),
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true
        };
        container.SetHtmlAsync(PaintHarness.Wrap(FormattableString.Invariant(
            $"<img id='b' src='{TestImages.Png(40, 30)}' style='display:block;margin:{top}px 0 0 {left}px;border:1px solid rgb(1,2,3)'>"))).GetAwaiter().GetResult();
        using (var layoutGraphics = new RecordingGraphics())
            container.PerformLayout(layoutGraphics);

        var g = new RecordingGraphics();
        PaintHarness.PaintBox(container, PaintHarness.FindById(container.Root!, "b")!, g);
        var topEdge = g.Log.OfType<RecordingGraphics.DrawRectCall>().Where(r => r.Color == Border && r.Width > r.Height).OrderBy(r => r.Y).First();
        var image = g.DrawImageCalls.Single().DestRect;

        Assert.AreEqual(topEdge.X + 1, image.X);
        Assert.AreEqual(topEdge.Y + 1, image.Y);
    }

    [TestMethod]
    [Spec("css-backgrounds-3", "#border-style")]
    [DataRow(10.3)]
    [DataRow(10.6)]
    public void HrAtFractionalPosition_PaintsOnWholePixels(double top)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(FormattableString.Invariant(
            $"<hr id='b' style='margin:{top}px 0 0 0.4px;width:40.3px;height:3px;background-color:rgb(10,20,30);border:1px solid rgb(1,2,3)'>")));

        var g = PaintHarness.PaintBox(container, PaintHarness.FindById(root, "b")!);
        var coordinates = g.Log.OfType<RecordingGraphics.DrawRectCall>().SelectMany(r => new[] { r.X, r.Y, r.Width, r.Height })
            .Concat(g.Log.OfType<RecordingGraphics.DrawPolygonCall>().SelectMany(p => p.Points.SelectMany(pt => new[] { pt.X, pt.Y })))
            .ToList();

        Assert.IsNotEmpty(coordinates);
        Assert.IsTrue(coordinates.All(c => c == Math.Floor(c)), string.Join(", ", coordinates));
    }

    [TestMethod]
    [Spec("css-ui-3", "#outline-props")]
    [DataRow(5.6, 10.4, 40.3, 20.7)]
    [DataRow(0.37, 0.51, 46.63, 21.51)]
    public void OutlineAtFractionalPosition_TouchesTheSnappedBackground(double left, double top, double width, double height)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(FormattableString.Invariant(
            $"<div id='b' style='margin:{top + 2}px 0 0 {left + 2}px;width:{width}px;height:{height}px;outline:2px solid rgb(4,5,6);background-color:rgb(10,20,30)'></div>")));
        var box = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, box);
        var fill = g.Log.OfType<RecordingGraphics.DrawRectCall>().Single(r => r.Color == Fill);
        var bands = g.Log.OfType<RecordingGraphics.DrawRectCall>().Where(r => r.Color == RColor.FromArgb(4, 5, 6)).ToList();

        Assert.AreEqual(4, bands.Count);
        Assert.IsTrue(bands.Any(b => b.Y + b.Height == fill.Y), "top band");
        Assert.IsTrue(bands.Any(b => b.Y == fill.Y + fill.Height), "bottom band");
        Assert.IsTrue(bands.Any(b => b.X + b.Width == fill.X && b.Height == fill.Height), "left band");
        Assert.IsTrue(bands.Any(b => b.X == fill.X + fill.Width && b.Height == fill.Height), "right band");
    }
}
