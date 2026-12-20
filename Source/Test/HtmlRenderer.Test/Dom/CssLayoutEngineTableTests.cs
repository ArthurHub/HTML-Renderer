using System.Linq;
using HtmlRenderer.Test.TestSupport;
using TheArtOfDev.HtmlRenderer.Core.Dom;

namespace HtmlRenderer.Test.Dom;

[TestClass]
public sealed class CssLayoutEngineTableTests
{
    [TestMethod]
    [Spec("css21", "tables.html#table-layout")]
    public void TableLayout_CalculatesCorrectDimensions()
    {
        var html = LayoutHarness.Wrap(
            "<table id='tbl' style='width:100%;border-collapse:collapse'>" +
            "<tr><td id='c1' style='border:1px solid black;padding:8px'>Cell 1</td><td id='c2' style='border:1px solid black;padding:8px'>Cell 2</td></tr>" +
            "<tr><td id='c3' style='border:1px solid black;padding:8px'>Cell 3</td><td id='c4' style='border:1px solid black;padding:8px'>Cell 4</td></tr>" +
            "</table>");

        var (root, _) = LayoutHarness.Layout(html);
        var c1 = LayoutHarness.FindById(root, "c1")!;
        var c2 = LayoutHarness.FindById(root, "c2")!;
        var c3 = LayoutHarness.FindById(root, "c3")!;
        var c4 = LayoutHarness.FindById(root, "c4")!;

        // The cells form a grid: rows share a top, columns share a left edge.
        Assert.AreEqual(c1.Location.Y, c2.Location.Y, 0.5);
        Assert.AreEqual(c3.Location.Y, c4.Location.Y, 0.5);
        Assert.AreEqual(c1.Location.X, c3.Location.X, 0.5);
        Assert.AreEqual(c2.Location.X, c4.Location.X, 0.5);
        Assert.IsGreaterThanOrEqualTo(c1.ActualRight - 1, c2.Location.X);
        Assert.IsGreaterThanOrEqualTo(c1.ActualBottom - 1, c3.Location.Y);
    }

    [TestMethod]
    [Spec("css21", "tables.html#table-layout")]
    public void TableLayout_WithColspan_CalculatesCorrectWidth()
    {
        var html = LayoutHarness.Wrap(
            "<table style='width:100%;border-collapse:collapse'>" +
            "<tr>" +
            "<td id='wide' colspan='2' style='border:1px solid black;padding:8px'>Wide Cell</td>" +
            "<td id='normal' style='border:1px solid black;padding:8px'>Normal</td>" +
            "</tr>" +
            "<tr>" +
            "<td style='border:1px solid black;padding:8px'>Cell 1</td>" +
            "<td style='border:1px solid black;padding:8px'>Cell 2</td>" +
            "<td style='border:1px solid black;padding:8px'>Cell 3</td>" +
            "</tr>" +
            "</table>");

        var (root, _) = LayoutHarness.Layout(html);
        var wideCell = LayoutHarness.FindById(root, "wide");
        var normalCell = LayoutHarness.FindById(root, "normal");

        Assert.IsNotNull(wideCell);
        Assert.IsNotNull(normalCell);

        var wideWidth = wideCell!.ActualRight - wideCell.Location.X;
        var normalWidth = normalCell!.ActualRight - normalCell.Location.X;

        Assert.IsTrue(wideWidth > normalWidth, "Colspan cell should be wider than single cell");
    }

    [TestMethod]
    [Spec("css21", "tables.html#height-layout")]
    public void TableLayout_WithRowspan_CalculatesCorrectHeight()
    {
        var html = LayoutHarness.Wrap(
            "<table style='border-collapse:collapse'>" +
            "<tr><td id='tall' rowspan='2' style='border:1px solid black;padding:8px'>Tall Cell</td><td id='c2' style='border:1px solid black;padding:8px'>Cell 2</td></tr>" +
            "<tr><td id='c3' style='border:1px solid black;padding:8px'>Cell 3</td></tr>" +
            "<tr><td style='border:1px solid black;padding:8px'>Cell 4</td><td style='border:1px solid black;padding:8px'>Cell 5</td></tr>" +
            "</table>");

        var (root, _) = LayoutHarness.Layout(html);
        var tallCell = LayoutHarness.FindById(root, "tall")!;
        var c2 = LayoutHarness.FindById(root, "c2")!;
        var c3 = LayoutHarness.FindById(root, "c3")!;

        // A cell spanning two rows is as tall as both rows together.
        Assert.AreEqual(c2.Location.Y, tallCell.Location.Y, 0.5);
        Assert.AreEqual(c3.ActualBottom, tallCell.ActualBottom, 0.5);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    [DataRow("")]
    [DataRow(" cellpadding=10")]
    [DataRow(" style='border-collapse:collapse'")]
    public void NestedTable_FitsIntoItsCell(string outerAttributes)
    {
        var cells = "<tr><td></td><td style='border:1px solid'>COL_A</td><td style='border:1px solid'>COL_B</td></tr>" +
                    "<tr><td style='border:1px solid'>Tomorrow</td><td style='border:1px solid'>Rain</td><td style='border:1px solid'>Snow</td></tr>";
        var html = LayoutHarness.Wrap($"<div style='padding:10px'><table{outerAttributes}><tr><td id='cell'><table id='inner'>{cells}</table></td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var inner = LayoutHarness.FindById(root, "inner")!;

        Assert.IsLessThanOrEqualTo(cell.ClientRight + 0.5, inner.ActualRight);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    [Spec("css21", "tables.html#collapsing-borders")]
    public void NestedCollapsedTable_KeepsItsCellBordersInsideTheCell()
    {
        var html = LayoutHarness.Wrap(
            "<div style='padding:10px'><table><tr><td id='cell'>" +
            "<table cellpadding=8 cellspacing=0 style='border-collapse:collapse'>" +
            "<tr><td id='first' style='border:1px solid'>Today</td><td id='last' style='border:1px solid'>Snow</td></tr>" +
            "</table></td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var first = LayoutHarness.FindById(root, "first")!;
        var last = LayoutHarness.FindById(root, "last")!;

        Assert.IsGreaterThanOrEqualTo(cell.ClientLeft - 0.01, first.Location.X);
        Assert.IsGreaterThanOrEqualTo(cell.ClientTop - 0.01, first.Location.Y);
        Assert.IsLessThanOrEqualTo(cell.ClientRight + 0.01, last.ActualRight);
        Assert.IsLessThanOrEqualTo(cell.ClientBottom + 0.01, last.ActualBottom);
    }

    [TestMethod]
    [Spec("css21", "tables.html#collapsing-borders")]
    public void CollapsedTableWithBorder_SharesItsBorderWithTheOuterCells()
    {
        var html = LayoutHarness.Wrap(
            "<div style='padding:10px'><table id='table' border=1 style='border-collapse:collapse'>" +
            "<tr><td id='first'>Today</td><td id='last'>Snow</td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var table = LayoutHarness.FindById(root, "table")!;
        var first = LayoutHarness.FindById(root, "first")!;
        var last = LayoutHarness.FindById(root, "last")!;

        Assert.AreEqual(table.Location.X, first.Location.X, 0.01);
        Assert.AreEqual(table.Location.Y, first.Location.Y, 0.01);
        Assert.AreEqual(table.ActualRight, last.ActualRight, 0.01);
        Assert.AreEqual(table.ActualBottom, last.ActualBottom, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#collapsing-borders")]
    [DataRow("border:3px solid", 2, 2)]
    [DataRow("border-left:3px solid", 2, 0)]
    [DataRow("border-top:1px solid", 0, 0)]
    public void CollapsedTableWithBorder_OverlapsItByOnePixel(string border, double left, double top)
    {
        var html = LayoutHarness.Wrap(
            $"<div style='padding:10px'><table id='table' style='border-collapse:collapse;{border}'>" +
            "<tr><td id='first'>Today</td><td id='last'>Snow</td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var table = LayoutHarness.FindById(root, "table")!;
        var first = LayoutHarness.FindById(root, "first")!;

        Assert.AreEqual(table.Location.X + left, first.Location.X, 0.01);
        Assert.AreEqual(table.Location.Y + top, first.Location.Y, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#collapsing-borders")]
    [Spec("html", "rendering.html#tables-2")]
    public void CollapsedTableAlignCenter_IsCenteredWithItsCellsInside()
    {
        var html = LayoutHarness.Wrap(
            "<div style='width:400px'><table id='table' align=center style='border-collapse:collapse'>" +
            "<tr><td id='first' style='border:1px solid'>Today</td><td id='last' style='border:1px solid'>Snow</td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var table = LayoutHarness.FindById(root, "table")!;
        var first = LayoutHarness.FindById(root, "first")!;
        var last = LayoutHarness.FindById(root, "last")!;

        Assert.AreEqual((400 - (table.ActualRight - table.Location.X)) / 2, table.Location.X, 0.5);
        Assert.AreEqual(table.Location.X, first.Location.X, 0.01);
        Assert.AreEqual(table.ActualRight, last.ActualRight, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#separated-borders")]
    public void SeparatedTable_KeepsItsBorderSpacingAtTheEdges()
    {
        var html = LayoutHarness.Wrap(
            "<table id='table' cellspacing=5 style='border:1px solid'>" +
            "<tr><td id='first'>Today</td><td id='last'>Snow</td></tr></table>");

        var (root, _) = LayoutHarness.Layout(html);
        var table = LayoutHarness.FindById(root, "table")!;
        var first = LayoutHarness.FindById(root, "first")!;
        var last = LayoutHarness.FindById(root, "last")!;

        Assert.AreEqual(table.ClientLeft + 5, first.Location.X, 0.01);
        Assert.AreEqual(table.ClientTop + 5, first.Location.Y, 0.01);
        Assert.AreEqual(table.ActualRight - 1 - 5, last.ActualRight, 0.01);
        Assert.AreEqual(table.ActualBottom - 1 - 5, last.ActualBottom, 0.01);
        Assert.AreEqual(first.ActualRight + 5, last.Location.X, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#height-layout")]
    public void MiddleAlignedCell_DoesntMoveABlockThatFillsIt()
    {
        var html = LayoutHarness.Wrap(
            "<table><tr><td id='cell' style='vertical-align:middle'>" +
            "<div id='block' style='padding-bottom:20px'>a</div></td></tr></table>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var block = LayoutHarness.FindById(root, "block")!;

        Assert.AreEqual(cell.ClientTop, block.Location.Y, 0.01);
        Assert.AreEqual(cell.ClientBottom, block.ActualBottom, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#height-layout")]
    [DataRow("middle", "<div id='block' style='margin-bottom:20px'>a</div>")]
    [DataRow("bottom", "<div id='block' style='margin-bottom:20px'>a</div>")]
    [DataRow("middle", "<div id='block' style='margin-bottom:20px'>a</div></td><td>b")]
    [DataRow("bottom", "<div id='block' style='margin-bottom:20px'>a</div></td><td>b")]
    [DataRow("bottom", "<div id='block' style='padding-bottom:20px'>a</div>")]
    [DataRow("middle", "<div id='block' style='position:relative;top:30px;padding-bottom:10px'>a</div>")]
    [DataRow("bottom", "<div id='block' style='position:relative;top:30px;padding-bottom:10px'>a</div>")]
    [DataRow("middle", "<div id='block'>a</div><div style='position:relative;top:-200px'><div style='position:absolute'>b</div></div>")]
    [DataRow("middle", "<div id='block'>a</div><div style='position:absolute;top:0'><div style='padding-bottom:200px'>b</div></div>")]
    [DataRow("middle", "<div id='block'>a</div><div style='display:none'><div style='padding-bottom:200px'>b</div></div>")]
    public void AlignedCell_DoesntMoveContentThatFillsIt(string verticalAlign, string content)
    {
        var html = LayoutHarness.Wrap($"<table><tr><td id='cell' style='vertical-align:{verticalAlign}'>{content}</td></tr></table>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var block = LayoutHarness.FindById(root, "block")!;

        Assert.AreEqual(cell.ClientTop, block.Location.Y - block.RelativeOffsetY, 0.01);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    public void NestedTable_InNarrowContainer_KeepsItsMinimumWidth()
    {
        var html = LayoutHarness.Wrap(
            "<div style='width:20px'><table><tr><td id='cell'><table id='inner'>" +
            "<tr><td>Alpha</td><td>Beta</td><td>Gamma</td></tr></table></td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var inner = LayoutHarness.FindById(root, "inner")!;

        Assert.IsLessThanOrEqualTo(cell.ClientRight + 0.5, inner.ActualRight);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    [DataRow("<tbody><tr><td>Alpha</td><td>Beta</td><td>Gamma</td></tr></tbody>")]
    [DataRow("<thead><tr><td>Alpha</td><td>Beta</td><td>Gamma</td></tr></thead>")]
    [DataRow("<tr><td colspan=2>AlphaBeta</td><td>Gamma</td></tr>")]
    [DataRow("<tr><td rowspan=2>AlphaAlpha</td><td>x</td></tr><tr><td>BetaBetaBeta</td></tr>")]
    [DataRow("<col width=200><col width=200><tr><td>a</td><td>b</td></tr>")]
    [DataRow("<tr><td>Alpha Beta</td><td>Gamma Delta</td></tr>")]
    [DataRow("<tr><td width=150>a</td><td>b</td></tr>")]
    [DataRow("<thead><tr><td rowspan=2>Alpha</td><td>Beta</td></tr></thead><tr><td>Gamma</td><td>Delta</td></tr>")]
    public void NestedTable_InNarrowContainer_KeepsTheMinimumWidthOfItsColumns(string rows)
    {
        var html = LayoutHarness.Wrap($"<div style='width:20px'><table><tr><td id='cell'><table id='inner'>{rows}</table></td></tr></table></div>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var inner = LayoutHarness.FindById(root, "inner")!;

        Assert.IsLessThanOrEqualTo(cell.ClientRight + 0.5, inner.ActualRight);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    [DataRow("", "<tr><td>Alpha Beta</td><td>Gamma Delta</td></tr>")]
    [DataRow(" width=300 cellspacing=0", "<tr><td>a</td></tr>")]
    public void NestedTable_InTableWithTooSmallWidth_KeepsItsMinimumWidth(string innerAttributes, string rows)
    {
        var html = LayoutHarness.Wrap($"<table width=20><tr><td id='cell'><table id='inner'{innerAttributes}>{rows}</table></td></tr></table>");

        var (root, _) = LayoutHarness.Layout(html);
        var cell = LayoutHarness.FindById(root, "cell")!;
        var inner = LayoutHarness.FindById(root, "inner")!;

        Assert.IsLessThanOrEqualTo(cell.ClientRight + 0.5, inner.ActualRight);
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    public void TableLayout_DistributesWidthEqually_WhenNoWidthsSpecified()
    {
        var html = LayoutHarness.Wrap(
            "<table style='width:600px;border-collapse:collapse'>" +
            "<tr>" +
            "<td id='c1' style='border:1px solid black;padding:8px'>Cell 1</td>" +
            "<td id='c2' style='border:1px solid black;padding:8px'>Cell 2</td>" +
            "<td id='c3' style='border:1px solid black;padding:8px'>Cell 3</td>" +
            "</tr>" +
            "</table>");

        var (root, _) = LayoutHarness.Layout(html, maxWidth: 1200);
        var cells = new[] { "c1", "c2", "c3" }
            .Select(id => LayoutHarness.FindById(root, id))
            .ToList();

        Assert.IsTrue(cells.All(c => c is not null));

        var widths = cells.Select(c => c!.ActualRight - c.Location.X).ToList();
        var avgWidth = widths.Average();

        foreach (var width in widths)
        {
            Assert.IsTrue(System.Math.Abs(width - avgWidth) < 5,
                $"Cell width {width} should be close to average {avgWidth}");
        }
    }

    [TestMethod]
    [Spec("css21", "tables.html#auto-table-layout")]
    public void TableLayout_RespectsSpecifiedColumnWidths()
    {
        var html = LayoutHarness.Wrap(
            "<table style='width:600pt;border-collapse:collapse'>" +
            "<tr>" +
            "<td id='wide' style='border:1px solid black;padding:8px;width:200pt'>Wide Cell</td>" +
            "<td id='auto1' style='border:1px solid black;padding:8px'>Auto</td>" +
            "<td id='auto2' style='border:1px solid black;padding:8px'>Auto</td>" +
            "<td id='auto3' style='border:1px solid black;padding:8px'>Auto</td>" +
            "</tr>" +
            "</table>");

        var (root, _) = LayoutHarness.Layout(html, maxWidth: 1200);
        var wideCell = LayoutHarness.FindById(root, "wide");
        var auto1Cell = LayoutHarness.FindById(root, "auto1");

        Assert.IsNotNull(wideCell);
        Assert.IsNotNull(auto1Cell);

        var wideWidth = wideCell!.ActualRight - wideCell.Location.X;
        var auto1Width = auto1Cell!.ActualRight - auto1Cell.Location.X;

        Assert.IsTrue(wideWidth >= 180, $"First cell should be approximately 200px wide (accounting for borders), but was {wideWidth}");
        Assert.IsTrue(auto1Width < wideWidth, $"Auto cell ({auto1Width}) should be narrower than the explicitly-widened first cell ({wideWidth})");
    }

    [TestMethod]
    public void TableLayout_DetectsPageBreaksCorrectly()
    {
        var html = LayoutHarness.Wrap(
            "<table style='width:100%;border-collapse:collapse;'>" +
            "<thead style='break-inside:avoid;'><tr><th style='border:1px solid black;padding:10px;'>Header</th></tr></thead>" +
            "<tbody>" +
            string.Concat(Enumerable.Range(1, 30).Select(i =>
                $"<tr><td style='border:1px solid black;padding:10px;'>Row {i}</td></tr>")) +
            "</tbody></table>");

        const double pageHeight = 400.0;
        var (root, container) = LayoutHarness.Layout(html, pageHeight: pageHeight, margin: 20);

        var table = FindTableBox(root);
        Assert.IsNotNull(table);

        var tableHeight = table!.ActualBottom - table.Location.Y;

        Assert.IsTrue(tableHeight > pageHeight, $"Table height ({tableHeight}) should exceed page height ({pageHeight})");
        Assert.IsNotNull(table.RepeatedHeaderRows);
        Assert.IsTrue(table.RepeatedHeaderRows!.Count >= 2,
            $"Should have at least 2 repeated header row-sets for a multi-page table, found {table.RepeatedHeaderRows.Count}");
    }

    [TestMethod]
    public void TableLayout_PositionsHeadersAtCorrectPageStarts()
    {
        var html = LayoutHarness.Wrap(
            // Deliberately not border-collapse:collapse/padding - see
            // CssLayoutEngineTablePageBreakTests.RepeatedThead_SinglePageBorderCollapseTable_... for a
            // dedicated, [Ignore]d test pinning down why that combination can shift a table's own top
            // fractionally off a page boundary and produce a spurious extra repeat.
            "<table style='width:100%;'>" +
            "<thead style='break-inside:avoid;'><tr><th style='height:20px;padding:0;margin:0;'>Header</th></tr></thead>" +
            "<tbody>" +
            string.Concat(Enumerable.Range(1, 10).Select(i =>
                $"<tr><td style='height:20px;padding:0;margin:0;'>Row {i}</td></tr>")) +
            "</tbody></table>");

        // Very short pages to force multiple page breaks.
        var (root, container) = LayoutHarness.Layout(html, pageHeight: 200, margin: 20);

        var table = FindTableBox(root);
        Assert.IsNotNull(table);
        Assert.IsNotNull(table!.RepeatedHeaderRows);
        Assert.IsTrue(table.RepeatedHeaderRows!.Count >= 1, "Should have at least one repeated header row-set");

        // Each repeated header row's own cell carries its real position - the row box itself is never
        // positioned by table layout (see CssLayoutEngineTablePageBreakTests' identical note).
        var headerYPositions = table.RepeatedHeaderRows
            .Select(row => row.Boxes.Count > 0 ? row.Boxes[0].Location.Y : row.Location.Y)
            .OrderBy(y => y)
            .ToList();

        // Every repeated header should land at one of this page grid's own real page tops.
        foreach (var y in headerYPositions)
        {
            var slot = container.PageIndexOf(y);
            Assert.AreEqual(container.PageTopOf(slot), y, 0.5, $"repeated header at Y={y} should sit flush at page-slot {slot}'s content top");
        }

        // If there are multiple repeats, they must be at different Y positions - not all collapsed onto
        // the same page.
        if (headerYPositions.Count > 1)
        {
            var uniquePositions = headerYPositions.Distinct().Count();
            Assert.IsTrue(uniquePositions > 1,
                $"Multiple repeated headers should be at different Y positions, but all {headerYPositions.Count} were the same");
        }
    }

    private static CssBox? FindTableBox(CssBox box)
    {
        if (box.Display == TheArtOfDev.HtmlRenderer.Core.Utils.CssConstants.Table)
            return box;

        foreach (var child in box.Boxes)
        {
            var found = FindTableBox(child);
            if (found is not null) return found;
        }

        return null;
    }
}
