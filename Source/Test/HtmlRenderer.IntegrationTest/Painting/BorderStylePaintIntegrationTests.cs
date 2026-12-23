using System;
using System.Linq;
using HtmlRenderer.IntegrationTest.TestSupport;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;

namespace HtmlRenderer.IntegrationTest.Painting;

[DoNotParallelize]
[TestClass]
public sealed class BorderStylePaintIntegrationTests
{
    [TestMethod]
    [DataRow("dotted")]
    [DataRow("dashed")]
    [DataRow("solid")]
    [DataRow("double")]
    [DataRow("groove")]
    [DataRow("ridge")]
    [DataRow("inset")]
    [DataRow("outset")]
    public void BorderStyle_AllCss1Keywords_DoNotThrowWhenPainted(string style)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            $"<div id='b' style='border: 12px {style} rgb(51,51,51)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        PaintHarness.PaintBox(container, div);
    }

    [TestMethod]
    [DataRow("inset", 50, 100)]
    [DataRow("outset", 100, 50)]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    [Spec("css-borders-4", "#border-style")]
    public void InsetAndOutset_DarkenOppositeSides(string style, int topLeft, int bottomRight)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            $"<div id='b' style='border:12px {style} rgb(100,100,100)'>x</div>"));

        var g = PaintHarness.PaintBox(container, PaintHarness.FindById(root, "b")!);

        // Painted in the order top, left, bottom, right
        var colors = g.Log.OfType<RecordingGraphics.DrawPolygonCall>().Select(p => p.Color).ToList();
        CollectionAssert.AreEqual(new[] { topLeft, topLeft, bottomRight, bottomRight }.Select(c => RColor.FromArgb(c, c, c)).ToList(), colors);
    }

    [Ignore("Gap, see Spec/css21.yml")]
    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderStyleDouble_DrawsTwoEqualWidthStripesWithGap()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-top-style: double; border-top-width: 12px; border-top-color: rgb(51,51,51)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, div);

        var stripes = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(2, stripes.Count);
        Assert.AreNotEqual(stripes[0].Y, stripes[1].Y, "expected two visually distinct stripes, not one merged stripe");
    }

    [Ignore("Gap, see Spec/css21.yml")]
    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderStyleGroove_OuterStripeIsDarker_InnerStripeIsBaseColor()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-top-style: groove; border-top-width: 12px; border-top-color: rgb(51,51,51)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, div);

        var stripes = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(2, stripes.Count);
        Assert.AreEqual(RColor.FromArgb(25, 25, 25), stripes[0].Color);
        Assert.AreEqual(RColor.FromArgb(51, 51, 51), stripes[1].Color);
    }

    [Ignore("Gap, see Spec/css21.yml")]
    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderRightStyleDouble_DrawsTwoEqualWidthVerticalStripesWithGap()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-right-style: double; border-right-width: 12px; border-right-color: rgb(51,51,51)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, div);

        var stripes = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(2, stripes.Count);
        Assert.IsTrue(stripes[0].Height > stripes[0].Width, "expected a vertical (right-edge) stripe");
        Assert.AreNotEqual(stripes[0].X, stripes[1].X, "expected two visually distinct vertical stripes");
    }

    [Ignore("Gap, see Spec/css21.yml")]
    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderLeftStyleGroove_OuterStripeIsDarker_InnerStripeIsBaseColor()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-left-style: groove; border-left-width: 12px; border-left-color: rgb(51,51,51)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, div);

        var stripes = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(2, stripes.Count);
        Assert.AreEqual(RColor.FromArgb(25, 25, 25), stripes[0].Color);
        Assert.AreEqual(RColor.FromArgb(51, 51, 51), stripes[1].Color);
    }

    [TestMethod]
    [Spec("css21", "box.html#border-color-properties")]
    [Spec("css-backgrounds-3", "#border-color")]
    public void BorderColorPerSide_ResolvesDistinctColorPerEdge()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='width:40px; height:40px; border-style:solid; border-width:4px; " +
            "border-top-color: rgb(1,0,0); border-right-color: rgb(0,1,0); " +
            "border-bottom-color: rgb(0,0,1); border-left-color: rgb(90,90,90)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        var g = PaintHarness.PaintBox(container, div);

        var edges = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(4, edges.Count);

        var horizontal = edges.Where(r => r.Width > r.Height).ToList();
        var vertical = edges.Where(r => r.Height > r.Width).ToList();
        Assert.AreEqual(2, horizontal.Count);
        Assert.AreEqual(2, vertical.Count);

        var top = horizontal.OrderBy(r => r.Y).First();
        var bottom = horizontal.OrderByDescending(r => r.Y).First();
        var left = vertical.OrderBy(r => r.X).First();
        var right = vertical.OrderByDescending(r => r.X).First();

        Assert.AreEqual(RColor.FromArgb(1, 0, 0), top.Color);
        Assert.AreEqual(RColor.FromArgb(0, 1, 0), right.Color);
        Assert.AreEqual(RColor.FromArgb(0, 0, 1), bottom.Color);
        Assert.AreEqual(RColor.FromArgb(90, 90, 90), left.Color);
    }

    [Ignore("Gap, see Spec/css-color-4.yml")]
    [TestMethod]
    [Spec("css-color-4", "#currentcolor-color")]
    public void BorderColorPerSide_CurrentColor_ResolvesToElementColor()
    {
        var (root, _) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='width:40px; height:40px; border-style:solid; border-width:4px; color: rgb(90,90,90); " +
            "border-left-color: currentcolor'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        Assert.AreEqual(RColor.FromArgb(90, 90, 90), div.ActualBorderLeftColor);
    }

    [Ignore("Gap, see Spec/css21.yml")]
    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderStyleRidge_IsMirrorImageOfGroove()
    {
        var (grooveRoot, grooveContainer) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-top-style: groove; border-top-width: 12px; border-top-color: rgb(51,51,51)'>x</div>"));
        var grooveDiv = PaintHarness.FindById(grooveRoot, "b")!;
        var grooveG = PaintHarness.PaintBox(grooveContainer, grooveDiv);
        var grooveStripes = grooveG.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();

        var (ridgeRoot, ridgeContainer) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-top-style: ridge; border-top-width: 12px; border-top-color: rgb(51,51,51)'>x</div>"));
        var ridgeDiv = PaintHarness.FindById(ridgeRoot, "b")!;
        var ridgeG = PaintHarness.PaintBox(ridgeContainer, ridgeDiv);
        var ridgeStripes = ridgeG.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();

        Assert.AreEqual(2, grooveStripes.Count);
        Assert.AreEqual(2, ridgeStripes.Count);

        Assert.AreEqual(grooveStripes[0].Color, ridgeStripes[1].Color);
        Assert.AreEqual(grooveStripes[1].Color, ridgeStripes[0].Color);
        Assert.AreNotEqual(grooveStripes[0].Color, grooveStripes[1].Color);
    }

    [TestMethod]
    public void BorderStyleDoubleWithRoundedCorners_FallsBackToASingleUnstripedStroke()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-top-style: double; border-top-width: 12px; border-top-color: rgb(51,51,51); border-radius: 8px'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;
        Assert.IsTrue(div.IsRounded);

        var g = PaintHarness.PaintBox(container, div);

        // RecordingGraphics doesn't log DrawPath, the absence of other shapes shows the rounded path was taken
        Assert.IsFalse(g.Log.OfType<RecordingGraphics.DrawLineCall>().Any());
        Assert.IsFalse(g.Log.OfType<RecordingGraphics.DrawRectCall>().Any());
        Assert.IsFalse(g.Log.OfType<RecordingGraphics.DrawPolygonCall>().Any());
    }

    [TestMethod]
    [DataRow("border-top:4px hidden")]
    [DataRow("border-right:4px hidden")]
    [DataRow("border-bottom:4px hidden")]
    [DataRow("border-left:4px hidden")]
    [DataRow("border-top:0 solid")]
    [DataRow("border-right:0 solid")]
    [DataRow("border-bottom:0 solid")]
    [DataRow("border-left:0 solid")]
    [DataRow("width:0;border-top:4px solid")]
    [DataRow("width:0;border-bottom:4px solid")]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css21", "box.html#border-width-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    [Spec("css-backgrounds-3", "#border-width")]
    public void HiddenZeroWidthOrEmptyBorder_PaintsNothing(string border)
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            $"<div id='b' style='width:40px;height:40px;{border} rgb(51,51,51)'></div>"));

        var g = PaintHarness.PaintBox(container, PaintHarness.FindById(root, "b")!);

        Assert.IsFalse(g.Log.Any(c => c is RecordingGraphics.DrawLineCall or RecordingGraphics.DrawRectCall or RecordingGraphics.DrawPolygonCall));
    }

    [TestMethod]
    [Spec("css21", "box.html#border-style-properties")]
    [Spec("css-backgrounds-3", "#border-style")]
    public void BorderStyleTwoValueShorthand_OnlyPaintsTheSolidSides()
    {
        var (root, container) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='width:40px; height:40px; border-width:4px; border-color:rgb(51,51,51); border-style: none solid'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        Assert.AreEqual("none", div.BorderTopStyle);
        Assert.AreEqual("solid", div.BorderRightStyle);
        Assert.AreEqual("none", div.BorderBottomStyle);
        Assert.AreEqual("solid", div.BorderLeftStyle);

        var g = PaintHarness.PaintBox(container, div);

        var edges = g.Log.OfType<RecordingGraphics.DrawRectCall>().ToList();
        Assert.AreEqual(2, edges.Count);
        Assert.IsTrue(edges.All(r => r.Height > r.Width), "expected only vertical (left/right) border edges");
        Assert.IsTrue(edges.All(r => r.Color == RColor.FromArgb(51, 51, 51)));
    }

    [TestMethod]
    [Spec("css21", "box.html#border-color-properties")]
    [Spec("css-backgrounds-3", "#border-color")]
    public void BorderColorFourValueShorthand_ResolvesTopRightBottomLeftPerSide()
    {
        var (root, _) = PaintHarness.Layout(PaintHarness.Wrap(
            "<div id='b' style='border-style:solid; border-width:1px; border-color: rgb(1,0,0) rgb(0,1,0) rgb(0,0,1) rgb(1,1,0)'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        Assert.AreEqual("rgb(1, 0, 0)", div.BorderTopColor);
        Assert.AreEqual("rgb(0, 1, 0)", div.BorderRightColor);
        Assert.AreEqual("rgb(0, 0, 1)", div.BorderBottomColor);
        Assert.AreEqual("rgb(1, 1, 0)", div.BorderLeftColor);
    }

    [TestMethod]
    [Spec("css21", "box.html#border-width-properties")]
    [Spec("css-backgrounds-3", "#border-width")]
    public void BorderWidthTwoValueShorthand_ThenLaterOneValue_OverridesAllSidesPerSpecificity()
    {
        var (root, _) = PaintHarness.Layout(
            "<html><head><style>#b { border-width: 0 2em; } #b { border-width: 1em; }</style></head>" +
            "<body style='margin:0'><div id='b' style='border-style:solid'></div></body></html>");
        var div = PaintHarness.FindById(root, "b")!;

        Assert.AreEqual("1em", div.BorderTopWidth);
        Assert.AreEqual("1em", div.BorderRightWidth);
        Assert.AreEqual("1em", div.BorderBottomWidth);
        Assert.AreEqual("1em", div.BorderLeftWidth);
    }

    [TestMethod]
    public void PresentationalBorderAttribute_OnAPlainElement_ForcesSolidOnAllSides()
    {
        var (root, _) = PaintHarness.Layout(PaintHarness.Wrap("<div id='b' border='1'>x</div>"));
        var div = PaintHarness.FindById(root, "b")!;

        Assert.AreEqual("solid", div.BorderTopStyle);
        Assert.AreEqual("solid", div.BorderRightStyle);
        Assert.AreEqual("solid", div.BorderBottomStyle);
        Assert.AreEqual("solid", div.BorderLeftStyle);
    }
}
