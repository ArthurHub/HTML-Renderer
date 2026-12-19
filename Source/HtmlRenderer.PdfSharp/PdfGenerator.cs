// "Therefore those skilled at the unorthodox
// are infinite as heaven and earth,
// inexhaustible as the great rivers.
// When they come to an end,
// they begin again,
// like the days and months;
// they die and are reborn,
// like the four seasons."
// 
// - Sun Tsu,
// "The Art of War"

using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TheArtOfDev.HtmlRenderer.Adapters;
using TheArtOfDev.HtmlRenderer.Core;
using TheArtOfDev.HtmlRenderer.Core.Entities;
using TheArtOfDev.HtmlRenderer.Core.Fragments;
using TheArtOfDev.HtmlRenderer.Core.Utils;
using TheArtOfDev.HtmlRenderer.PdfSharp.Adapters;

namespace TheArtOfDev.HtmlRenderer.PdfSharp
{
    /// <summary>
    /// TODO:a add doc
    /// </summary>
    public static class PdfGenerator
    {
        /// <summary>
        /// Adds a font mapping from <paramref name="fromFamily"/> to <paramref name="toFamily"/> iff the <paramref name="fromFamily"/> is not found.<br/>
        /// When the <paramref name="fromFamily"/> font is used in rendered HTML and is not found in existing 
        /// fonts (installed or added) it will be replaced by <paramref name="toFamily"/>.<br/>
        /// </summary>
        /// <remarks>
        /// This font mapping can be used as a fallback in case the requested font is not installed in the client system.
        /// </remarks>
        /// <param name="fromFamily">the font family to replace</param>
        /// <param name="toFamily">the font family to replace with</param>
        public static void AddFontFamilyMapping(string fromFamily, string toFamily)
        {
            ArgChecker.AssertArgNotNullOrEmpty(fromFamily, "fromFamily");
            ArgChecker.AssertArgNotNullOrEmpty(toFamily, "toFamily");

            PdfSharpAdapter.Instance.AddFontFamilyMapping(fromFamily, toFamily);
        }

        /// <summary>
        /// Registers a custom directory to search for font files (TTF/OTF).<br/>
        /// Fonts in this directory will be discovered and made available for rendering.
        /// </summary>
        /// <remarks>
        /// This will automatically trigger a rediscovery of all fonts.
        /// </remarks>
        /// <param name="fontDirectory">the directory path containing font files</param>
        public static void RegisterCustomFontDirectory(string fontDirectory)
        {
            ArgChecker.AssertArgNotNullOrEmpty(fontDirectory, "fontDirectory");

            PdfSharpAdapter.Instance.FontResolver.RegisterCustomFontDirectory(fontDirectory);
            
            // Trigger a rediscovery
            var fontFamilies = PdfSharpAdapter.Instance.FontResolver.DiscoverFontFamilies();
            
            foreach (var fontFamily in fontFamilies)
            {
                PdfSharpAdapter.Instance.AddFontFamily(new FontFamilyAdapter(new XFontFamily(fontFamily)));
            }
        }

        /// <summary>
        /// Parse the given stylesheet to <see cref="CssData"/> object.<br/>
        /// If <paramref name="combineWithDefault"/> is true the parsed CSS blocks are added to the 
        /// default CSS data (as defined by W3), merged if class name already exists. If false only the data in the given stylesheet is returned.
        /// </summary>
        /// <seealso cref="http://www.w3.org/TR/CSS21/sample.html"/>
        /// <param name="stylesheet">the stylesheet source to parse</param>
        /// <param name="combineWithDefault">true - combine the parsed CSS data with default CSS data, false - return only the parsed CSS data</param>
        /// <returns>the parsed CSS data</returns>
        public static CssData ParseStyleSheet(string stylesheet, bool combineWithDefault = true)
        {
            return CssData.Parse(PdfSharpAdapter.Instance, stylesheet, combineWithDefault);
        }

        /// <summary>
        /// Create PDF document from given HTML.<br/>
        /// </summary>
        /// <param name="html">HTML source to create PDF from</param>
        /// <param name="pageSize">the page size to use for each page in the generated pdf </param>
        /// <param name="margin">the margin to use between the HTML and the edges of each page</param>
        /// <param name="cssData">optional: the style to use for HTML rendering (default - use W3 default style)</param>
        /// <param name="stylesheetLoad">optional: can be used to overwrite stylesheet resolution logic</param>
        /// <param name="imageLoad">optional: can be used to overwrite image resolution logic</param>
        /// <returns>the generated image of the HTML</returns>
        public static async Task<PdfDocument> GeneratePdfAsync(string html, PageSize pageSize, int margin = 20, CssData cssData = null, EventHandler<HtmlStylesheetLoadEventArgs> stylesheetLoad = null, EventHandler<HtmlImageLoadEventArgs> imageLoad = null)
        {
            var config = new PdfGenerateConfig();
            config.PageSize = pageSize;
            config.SetMargins(margin);
            return await GeneratePdfAsync(html, config, cssData, stylesheetLoad, imageLoad).ConfigureAwait(false);
        }

        /// <summary>
        /// Create PDF document from given HTML.<br/>
        /// </summary>
        /// <param name="html">HTML source to create PDF from</param>
        /// <param name="config">the configuration to use for the PDF generation (page size/page orientation/margins/etc.)</param>
        /// <param name="cssData">optional: the style to use for HTML rendering (default - use W3 default style)</param>
        /// <param name="stylesheetLoad">optional: can be used to overwrite stylesheet resolution logic</param>
        /// <param name="imageLoad">optional: can be used to overwrite image resolution logic</param>
        /// <returns>the generated image of the HTML</returns>
        public static async Task<PdfDocument> GeneratePdfAsync(string html, PdfGenerateConfig config, CssData cssData = null, EventHandler<HtmlStylesheetLoadEventArgs> stylesheetLoad = null, EventHandler<HtmlImageLoadEventArgs> imageLoad = null)
        {
            // validate the page area before creating the document
            ResolvePageSizes(config);

            // create PDF document to render the HTML into
            var document = new PdfDocument();

            // add rendered PDF pages to document
            await AddPdfPagesAsync(document, html, config, cssData, stylesheetLoad, imageLoad).ConfigureAwait(false);

            return document;
        }

        /// <summary>
        /// Create PDF pages from given HTML and appends them to the provided PDF document.<br/>
        /// </summary>
        /// <param name="document">PDF document to append pages to</param>
        /// <param name="html">HTML source to create PDF from</param>
        /// <param name="pageSize">the page size to use for each page in the generated pdf </param>
        /// <param name="margin">the margin to use between the HTML and the edges of each page</param>
        /// <param name="cssData">optional: the style to use for HTML rendering (default - use W3 default style)</param>
        /// <param name="stylesheetLoad">optional: can be used to overwrite stylesheet resolution logic</param>
        /// <param name="imageLoad">optional: can be used to overwrite image resolution logic</param>
        /// <returns>the generated image of the HTML</returns>
        public static Task AddPdfPagesAsync(PdfDocument document, string html, PageSize pageSize, int margin = 20, CssData cssData = null, EventHandler<HtmlStylesheetLoadEventArgs> stylesheetLoad = null, EventHandler<HtmlImageLoadEventArgs> imageLoad = null)
        {
            var config = new PdfGenerateConfig();
            config.PageSize = pageSize;
            config.SetMargins(margin);
            return AddPdfPagesAsync(document, html, config, cssData, stylesheetLoad, imageLoad);
        }

        /// <summary>
        /// Create PDF pages from given HTML and appends them to the provided PDF document.<br/>
        /// </summary>
        /// <param name="document">PDF document to append pages to</param>
        /// <param name="html">HTML source to create PDF from</param>
        /// <param name="config">the configuration to use for the PDF generation (page size/page orientation/margins/etc.)</param>
        /// <param name="cssData">optional: the style to use for HTML rendering (default - use W3 default style)</param>
        /// <param name="stylesheetLoad">optional: can be used to overwrite stylesheet resolution logic</param>
        /// <param name="imageLoad">optional: can be used to overwrite image resolution logic</param>
        /// <returns>the generated image of the HTML</returns>
        public static async Task AddPdfPagesAsync(PdfDocument document, string html, PdfGenerateConfig config, CssData cssData = null, EventHandler<HtmlStylesheetLoadEventArgs> stylesheetLoad = null, EventHandler<HtmlImageLoadEventArgs> imageLoad = null)
        {
            var (orgPageSize, pageSize) = ResolvePageSizes(config);

            if (!string.IsNullOrEmpty(html))
            {
                using (var container = new HtmlContainer())
                {
                    if (stylesheetLoad != null)
                        container.StylesheetLoad += stylesheetLoad;
                    if (imageLoad != null)
                        container.ImageLoad += imageLoad;

                    container.Location = new XPoint(config.MarginLeft, config.MarginTop);
                    container.MaxSize = new XSize(pageSize.Width, 0);
                    await container.SetHtmlAsync(html, cssData).ConfigureAwait(false);
                    container.PageSize = pageSize;
                    container.MarginBottom = config.MarginBottom;
                    container.MarginLeft = config.MarginLeft;
                    container.MarginRight = config.MarginRight;
                    container.MarginTop = config.MarginTop;

                    // layout the HTML with the page width restriction to know how many pages are required
                    using (var measure = XGraphics.CreateMeasureContext(pageSize, XGraphicsUnit.Point, XPageDirection.Downwards))
                    {
                        container.PerformLayout(measure);
                    }

                    // One PDF page per fragmentainer, pages without content have none.
                    var tree = container.FragmentTree;
                    foreach (var fragmentainer in tree?.Fragmentainers ?? (IReadOnlyList<FragmentainerFragment>)Array.Empty<FragmentainerFragment>())
                    {
                        var page = document.AddPage();
                        page.Height = XUnit.FromPoint(orgPageSize.Height);
                        page.Width = XUnit.FromPoint(orgPageSize.Width);
                        page.Orientation = config.PageOrientation;

                        using (var g = XGraphics.FromPdfPage(page))
                        {
                            g.IntersectClip(new XRect(0, 0, page.Width.Point, page.Height.Point));

                            container.PerformPaint(g, fragmentainer);
                        }
                    }

                    // add web links and anchors
                    HandleLinks(document, container, orgPageSize, tree);
                }
            }
        }



        #region Private/Protected methods

        /// <summary>
        /// Resolve the page size and the printable area left after the margins, and reject an empty or negative printable area
        /// with a message that names the values involved.
        /// </summary>
        private static (XSize OrgPageSize, XSize PrintableSize) ResolvePageSizes(PdfGenerateConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            XSize orgPageSize;
            // get the size of each page to layout the HTML in
            if (config.PageSize != PageSize.Undefined)
                orgPageSize = PageSizeConverter.ToSize(config.PageSize);
            else
                orgPageSize = config.ManualPageSize;

            if (config.PageOrientation == PageOrientation.Landscape)
            {
                // invert pagesize for landscape
                orgPageSize = new XSize(orgPageSize.Height, orgPageSize.Width);
            }

            double contentWidth = orgPageSize.Width - config.MarginLeft - config.MarginRight;
            double contentHeight = orgPageSize.Height - config.MarginTop - config.MarginBottom;
            // Nothing can be laid out in a zero area, and a zero height turns pagination off, NaN fails the check as well
            if (!(contentWidth > 0) || !(contentHeight > 0))
            {
                throw new ArgumentException(
                    FormattableString.Invariant($"The margins leave no page area ({contentWidth:0.##} x {contentHeight:0.##} points): page size {orgPageSize.Width:0.##} x {orgPageSize.Height:0.##}, margins left {config.MarginLeft}, right {config.MarginRight}, top {config.MarginTop}, bottom {config.MarginBottom}."),
                    nameof(config));
            }

            return (orgPageSize, new XSize(contentWidth, contentHeight));
        }

        /// <summary>
        /// Handle HTML links by create PDF Documents link either to external URL or to another page in the document.
        /// </summary>
        private static void HandleLinks(PdfDocument document, HtmlContainer container, XSize orgPageSize, FragmentTree tree)
        {
            if (tree == null || tree.Fragmentainers.Count == 0)
                return;

            // Pagination slot -> PDF page index, a content-empty slot gets no page (css-page-3 §3.2).
            var slotToPage = new Dictionary<int, int>();
            for (var pageIndex = 0; pageIndex < tree.Fragmentainers.Count; pageIndex++)
            {
                slotToPage[tree.Fragmentainers[pageIndex].SlotIndex] = pageIndex;
            }

            foreach (var link in container.GetLinks())
            {
                foreach (var fragmentainer in tree.Fragmentainers)
                {
                    var bandTop = fragmentainer.Geometry.Top;
                    var bandBottom = bandTop + fragmentainer.Geometry.Height;
                    if (link.Rectangle.Top >= bandBottom || link.Rectangle.Bottom <= bandTop)
                        continue; // this link has no part on this fragmentainer's page

                    var pageIndex = slotToPage[fragmentainer.SlotIndex];

                    // fucking position is from the bottom of the page
                    var xRect = new XRect(link.Rectangle.Left, orgPageSize.Height - (link.Rectangle.Height + link.Rectangle.Top - fragmentainer.LocalOriginY), link.Rectangle.Width, link.Rectangle.Height);

                    if (link.IsAnchor)
                    {
                        // create link to another page in the document
                        var anchorPageIdx = AnchorPage(container, tree, slotToPage, link.AnchorId);
                        // document links to the same page as the link is not allowed
                        if (anchorPageIdx.HasValue && pageIndex != anchorPageIdx.Value)
                        {
                            document.Pages[pageIndex].AddDocumentLink(new PdfRectangle(xRect), anchorPageIdx.Value + 1); // PdfSharp page numbers are one-based
                        }
                    }
                    else
                    {
                        // create link to URL
                        document.Pages[pageIndex].AddWebLink(new PdfRectangle(xRect), link.Href);
                    }
                }
            }
        }

        /// <summary>
        /// The pagination slot whose content band contains document-space Y coordinate <paramref name="y"/>,
        /// or null if it falls in no materialized fragmentainer's band (e.g. an anchor inside a
        /// content-empty page slot that was skipped, or past the end of the document).
        /// </summary>
        /// <summary>
        /// The PDF page index the fragment of an anchor link points to, null if it points nowhere.
        /// </summary>
        /// <remarks>
        /// An empty fragment, and top without an element of that id, is the top of the document, HTML 7.4.6.4.
        /// </remarks>
        private static int? AnchorPage(HtmlContainer container, FragmentTree tree, Dictionary<int, int> slotToPage, string fragment)
        {
            var anchorRect = fragment.Length > 0 ? container.GetElementRectangle(fragment) : null;
            if (!anchorRect.HasValue)
                return fragment.Length == 0 || string.Equals(fragment, "top", StringComparison.OrdinalIgnoreCase) ? 0 : null;

            var anchorSlot = SlotContaining(tree, anchorRect.Value.Top);
            return anchorSlot.HasValue && slotToPage.TryGetValue(anchorSlot.Value, out var anchorPageIdx) ? anchorPageIdx : null;
        }

        private static int? SlotContaining(FragmentTree tree, double y)
        {
            foreach (var fragmentainer in tree.Fragmentainers)
            {
                var bandTop = fragmentainer.Geometry.Top;
                if (y >= bandTop && y < bandTop + fragmentainer.Geometry.Height)
                    return fragmentainer.SlotIndex;
            }
            return null;
        }

        #endregion
    }
}
