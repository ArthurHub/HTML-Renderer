using HtmlRenderer.IntegrationTest.TestSupport;
using TheArtOfDev.HtmlRenderer.Core.Dom;

namespace HtmlRenderer.IntegrationTest.Text;

[DoNotParallelize]
[TestClass]
public sealed class TextAlignIntegrationTests
{
    private const double Delta = 1.0;

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Left_PacksTextAgainstTheLeftEdge()
    {
        var word = Words("<p id='p' style='margin:0;text-align:left;width:200px'>hi</p>").Single();

        Assert.AreEqual(0, word.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#white-space-phase-2")]
    [Spec("css-text-4", "#white-space-phase-2")]
    public void Right_PacksTextAgainstTheRightEdge_IgnoringTheTrailingSpace()
    {
        var word = Words("<p id='p' style='margin:0;text-align:right;width:200px'>hi </p>").Single();

        Assert.AreEqual(200, word.Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Center_CentersTheTextInTheLineBox()
    {
        var word = Words("<p id='p' style='margin:0;text-align:center;width:200px'>hi</p>").Single();

        Assert.AreEqual(200 - word.Right, word.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Right_AppliesToEveryLine()
    {
        var words = Words("<p id='p' style='margin:0;width:60px;text-align:right'>AAA BBB CCC DDD</p>");

        foreach (var line in words.GroupBy(w => w.Top))
            Assert.AreEqual(60, line.Max(w => w.Right), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void TextAlign_IsInherited()
    {
        var word = Words("<div style='text-align:right;width:200px'><p id='p' style='margin:0'>hi</p></div>").Single();

        Assert.AreEqual(200, word.Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_MakesAllButTheLastLineFlushWithBothSides()
    {
        var lines = Words("<p id='p' style='margin:0;text-align:justify;width:100px'>aa bb cc dd ee ff gg hh ii jj</p>")
            .GroupBy(w => w.Top).OrderBy(g => g.Key).ToList();

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(0, lines[0].Min(w => w.Left), Delta);
        Assert.AreEqual(100, lines[0].Max(w => w.Right), Delta);
        Assert.AreEqual(0, lines[1].Min(w => w.Left), Delta);
        Assert.IsTrue(lines[1].Max(w => w.Right) < 90, "the last line keeps its natural spacing");
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css21", "text.html#indentation-prop")]
    [Spec("css-text-3", "#expanding-text")]
    public void Justify_WithTextIndent_StartsTheFirstLineAtTheIndent()
    {
        var lines = Words("<p id='p' style='margin:0;text-align:justify;text-indent:30px;width:200px'>"
                          + "aaa bbb ccc ddd eee fff ggg hhh iii jjj kkk lll mmm nnn ooo ppp qqq rrr</p>")
            .GroupBy(w => w.Top).OrderBy(g => g.Key).Select(g => g.OrderBy(w => w.Left).ToList()).ToList();

        Assert.IsGreaterThan(2, lines.Count);
        Assert.AreEqual(30, lines[0][0].Left, Delta);
        Assert.AreEqual(0, lines[1][0].Left, Delta);

        foreach (var line in lines.Take(lines.Count - 1))
        {
            Assert.AreEqual(200, line[^1].Right, Delta);
            for (var i = 1; i < line.Count; i++)
                Assert.IsGreaterThanOrEqualTo(line[i - 1].Right, line[i].Left);
        }
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    public void Center_InABlockWithEndPaddingAndBorder_CentersInTheContentBox()
    {
        var words = Words("<p id='p' style='margin:0;text-align:center;width:200px;padding-right:16px;border-right:4px solid'>aaa bbb</p>");

        Assert.AreEqual(200 - words.Max(w => w.Right), words.Min(w => w.Left), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    public void Center_ImageWithEndPaddingAndBorder_CentersItsBorderBox()
    {
        var root = TestImages.Layout(
            $"<p style='margin:0;text-align:center;width:200px'><img id='i' style='padding-right:16px;border-right:4px solid' src='{TestImages.Png(10, 10)}'></p>");
        var image = TestImages.ImageRect(root, "i");

        Assert.AreEqual(30, image.Width, Delta);
        Assert.AreEqual(200 - image.Right, image.Left, Delta);
    }

    [TestMethod]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Center_WordWiderThanTheLine_IsStartAligned()
    {
        var (root, _) = LayoutHarness.Layout(
            LayoutHarness.Wrap("<p id='p' style='margin:0;text-align:center;width:40px'>aaaaaaaaaaaaaaaaaaaa</p>"));
        var word = LayoutHarness.Descendants(root).SelectMany(b => b.Words).Single();

        Assert.AreEqual(0, word.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    public void Right_InlineBoxEndPaddingAndBorder_StayInsideTheContentBox()
    {
        var (root, _) = LayoutHarness.Layout(LayoutHarness.Wrap(
            "<p style='margin:0;text-align:right;width:200px'>aaa <span id='s' style='padding-right:15px;border-right:5px solid'>bbb</span></p>"));

        Assert.AreEqual(200, LayoutHarness.FindById(root, "s")!.Rectangles.Values.Single().Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    public void Center_InlineBoxEndPaddingAndBorder_AreCenteredWithTheLine()
    {
        var (root, _) = LayoutHarness.Layout(LayoutHarness.Wrap(
            "<p id='p' style='margin:0;text-align:center;width:200px'>aaa <span id='s' style='padding-right:15px;border-right:5px solid'>bbb</span></p>"));

        var left = LayoutHarness.FindById(root, "p")!.Boxes[0].Words[0].Left;
        var right = LayoutHarness.FindById(root, "s")!.Rectangles.Values.Single().Right;
        Assert.AreEqual(left, 200 - right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void InitialValue_InRtl_ActsAsRight()
    {
        var word = Words("<p id='p' dir='rtl' style='margin:0;width:200px'>hi</p>").Single();

        Assert.AreEqual(200, word.Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_DoesntAlterPreservedWhiteSpace()
    {
        var words = Words("<p id='p' style='margin:0;text-align:justify;white-space:pre;width:300px'>a b\nc d</p>");
        var a = words.First(w => w.Text == "a");
        var space = words.First(w => w.Text == " ");

        Assert.AreEqual(a.Right, space.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    [DataRow("The HTML<b>rend</b>erer", "HTML", "rend")]
    [DataRow("The HTML<b>rend</b>erer", "rend", "erer")]
    [DataRow("The non-public", "non-", "public")]
    public void Justify_DoesntStretchWithinAWord(string start, string first, string second)
    {
        var words = Words($"<p id='p' style='margin:0;text-align:justify;width:250px'>{start} ipsum dolor sit amet consectetur adipiscing elit sed do eiusmod tempor</p>");
        var a = words.First(w => w.Text.Trim() == first);
        var b = words.First(w => w.Text.Trim() == second);

        Assert.AreEqual(a.Top, b.Top, Delta);
        Assert.AreEqual(a.Right, b.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Right_NestedInlineBoxes_CountAllTheirEndPadding()
    {
        var (root, _) = LayoutHarness.Layout(LayoutHarness.Wrap(
            "<p style='margin:0;text-align:right;width:200px'>aaa <span id='s' style='padding-right:15px'><b style='padding-right:10px'>bbb</b></span></p>"));

        Assert.AreEqual(200, LayoutHarness.FindById(root, "s")!.Rectangles.Values.Single().Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Right_InlineBoxContinuingOnTheNextLine_HasNoEndPaddingOnTheFirst()
    {
        var lines = Lines("<p id='p' style='margin:0;text-align:right;width:60px'><span style='padding-right:20px'>AAAAA BBB</span></p>");

        Assert.IsGreaterThan(1, lines.Count);
        Assert.AreEqual(60, lines[0].Max(w => w.Right), Delta);
        Assert.AreEqual(40, lines[^1].Max(w => w.Right), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void InitialValue_InRtl_AlignsEveryLineRight()
    {
        var lines = Lines("<p id='p' dir='rtl' style='margin:0;width:60px'>AAA BBB CCC DDD</p>");

        Assert.IsGreaterThan(1, lines.Count);
        foreach (var line in lines)
            Assert.AreEqual(60, line.Max(w => w.Right), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Justify_InRtl_AlignsTheLastLineRight()
    {
        var lines = Lines("<p id='p' dir='rtl' style='margin:0;text-align:justify;width:100px'>aa bb cc dd ee ff gg hh ii jj</p>");

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(0, lines[0].Min(w => w.Left), Delta);
        Assert.AreEqual(100, lines[0].Max(w => w.Right), Delta);
        Assert.AreEqual(100, lines[1].Max(w => w.Right), Delta);
        Assert.IsGreaterThan(10, lines[1].Min(w => w.Left));
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#text-align-property")]
    [Spec("css-text-4", "#text-align-property")]
    public void Justify_LineBeforeAForcedBreak_KeepsItsSpacing()
    {
        var lines = Lines("<p id='p' style='margin:0;text-align:justify;width:300px'>aa bb<br>cc dd</p>");

        Assert.AreEqual(2, lines.Count);
        Assert.IsLessThan(100, lines[0].Max(w => w.Right));
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_KeepsThePaddingOfAnInlineBox()
    {
        var words = Words("<p id='p' style='margin:0;text-align:justify;width:250px'>The <b style='padding:0 20px'>rend</b>erer ipsum dolor sit amet consectetur adipiscing elit sed do eiusmod</p>");
        var a = words.First(w => w.Text == "rend");
        var b = words.First(w => w.Text == "erer");

        Assert.AreEqual(a.Top, b.Top, Delta);
        Assert.AreEqual(a.Right + 20, b.Left, Delta);
        Assert.AreEqual(250, words.Where(w => w.Top == a.Top).Max(w => w.Right), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_StretchesTheSpaceBetweenTwoElements()
    {
        var lines = Lines("<p id='p' style='margin:0;text-align:justify;width:100px'><b>aaaa</b> <b>bbbb</b> <b>cccccccccccc</b></p>");

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(0, lines[0][0].Left, Delta);
        Assert.AreEqual(100, lines[0][1].Right, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_SingleWordLine_StaysAtTheStart()
    {
        var lines = Lines("<p id='p' style='margin:0;text-align:justify;width:100px'>aaaaaaaa bbbbbbbbbb</p>");

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(0, lines[0][0].Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_WithPadding_StartsEveryLineAtTheContentEdge()
    {
        var lines = Lines("<div><p id='p' style='margin:0 0 0 10px;padding-left:20px;text-align:justify;width:100px'>aa bb cc dd ee ff gg hh ii jj</p></div>");

        Assert.IsGreaterThan(1, lines.Count);
        foreach (var line in lines)
            Assert.AreEqual(30, line.Min(w => w.Left), Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_PreWrap_KeepsThePreservedSpaces()
    {
        var words = Words("<p id='p' style='margin:0;text-align:justify;white-space:pre-wrap;width:100px'>aa bb cc dd ee ff gg hh ii jj</p>");
        var a = words.First(w => w.Text == "aa");
        var b = words.First(w => w.Text == "bb");

        Assert.AreEqual(a.Right, words.First(w => w.IsSpaces).Left, Delta);
        Assert.AreEqual(words.First(w => w.IsSpaces).Right, b.Left, Delta);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    [DataRow("\u65E5\u672C\u8A9E", true)]
    [DataRow("\uD55C\uAD6D\uC5B4", false)]
    public void Justify_StretchesBetweenIdeographs_ButNotWithinAKoreanWord(string word, bool stretches)
    {
        var words = Words($"<p id='p' style='margin:0;text-align:justify;width:120px'>{word} aaaa bbbbbbbbbbbbbbbb</p>");
        var natural = Words($"<p id='p' style='margin:0;width:120px'>{word} aaaa bbbbbbbbbbbbbbbb</p>");

        Assert.AreEqual(words[0].Top, words[3].Top, Delta);
        Assert.AreEqual(120, words[3].Right, Delta);
        if (stretches)
            Assert.IsGreaterThan(natural[1].Left + 1, words[1].Left);
        else
            Assert.AreEqual(natural[1].Left, words[1].Left, Delta);
    }

    [TestMethod]
    [Spec("css-text-3", "#expanding-text")]
    [Spec("css-text-4", "#expanding-text")]
    public void Justify_StretchesAfterAnIdeographWithAFixedWidthSpace()
    {
        const string text = "\u6F22&#x3000;ab aaaa bbbbbbbbbbbbbbbb";
        var words = Words($"<p id='p' style='margin:0;text-align:justify;width:120px'>{text}</p>");
        var natural = Words($"<p id='p' style='margin:0;width:120px'>{text}</p>");

        Assert.AreEqual(words[0].Top, words[2].Top, Delta);
        Assert.IsGreaterThan(natural[1].Left + 1, words[1].Left);
    }

    [TestMethod]
    [Spec("css21", "text.html#alignment-prop")]
    [Spec("css21", "visuren.html#inline-formatting")]
    [DataRow("left")]
    [DataRow("justify")]
    public void WrappedLines_InAPaddedBlock_StartAtTheContentEdge(string align)
    {
        var lines = Lines($"<div><p id='p' style='margin:0 0 0 10px;padding-left:20px;border-left:5px solid;text-align:{align};width:60px'>AAA BBB CCC DDD EEE</p></div>");

        Assert.IsGreaterThan(2, lines.Count);
        foreach (var line in lines)
            Assert.AreEqual(35, line.Min(w => w.Left), Delta);
    }

    [Ignore("Gap, see Spec/css-text-3.yml")]
    [TestMethod]
    [Spec("css-text-3", "#bidi-linebox")]
    [Spec("css-text-4", "#bidi-linebox")]
    public void WordWiderThanTheLine_InRtl_SticksOutOnTheLeft()
    {
        var word = Words("<p id='p' dir='rtl' style='margin:0;width:40px'>aaaaaaaaaaaaaaaaaaaa</p>").Single();

        Assert.AreEqual(40, word.Right, Delta);
    }

    private static List<List<CssRect>> Lines(string bodyHtml)
    {
        return Words(bodyHtml).GroupBy(w => w.Top).OrderBy(g => g.Key).Select(g => g.OrderBy(w => w.Left).ToList()).ToList();
    }

    private static List<CssRect> Words(string bodyHtml)
    {
        var (root, _) = LayoutHarness.Layout(LayoutHarness.Wrap(bodyHtml));
        return LayoutHarness.Descendants(LayoutHarness.FindById(root, "p")!)
            .SelectMany(b => b.Words)
            .Where(w => !w.IsLineBreak)
            .ToList();
    }
}
