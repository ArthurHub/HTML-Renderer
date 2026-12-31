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

using System;
using System.Collections.Generic;

namespace TheArtOfDev.HtmlRenderer.Core.Utils
{
    internal static class HtmlUtils
    {
        #region Fields and Consts

        /// <summary>
        /// Elements the parser never opens (HTML §13.2.6.4.7). Not the spec's list of void elements: embed,
        /// keygen, source, track, wbr and bgsound are missing, isindex isn't special anymore.
        /// </summary>
        private static readonly List<string> _list = new List<string>(
            new[]
            {
                "area", "base", "basefont", "br", "col",
                "frame", "hr", "img", "input", "isindex",
                "link", "meta", "param"
            }
            );

        /// <summary>
        /// the html encode\decode pairs
        /// </summary>
        private static readonly KeyValuePair<string, string>[] _encodeDecode = new[]
        {
            new KeyValuePair<string, string>("&lt;", "<"),
            new KeyValuePair<string, string>("&gt;", ">"),
            new KeyValuePair<string, string>("&quot;", "\""),
            new KeyValuePair<string, string>("&amp;", "&"),
        };

        #endregion

        /// <summary>
        /// Whether the element is void, i.e. never has content. <paramref name="tagName"/> must be lowercase.
        /// </summary>
        public static bool IsSingleTag(string tagName)
        {
            return _list.Contains(tagName);
        }

        /// <summary>
        /// Whether character references in the element's text aren't decoded (HTML §13.2.5.3 and §13.2.5.5).
        /// </summary>
        public static bool IsRawTextElement(string tagName)
        {
            switch (tagName.ToLowerInvariant())
            {
                case "style":
                case "xmp":
                case "iframe":
                case "noembed":
                case "noframes":
                case "plaintext":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether a <paramref name="tagName"/> start tag closes the current element (HTML §13.2.6.4.7,
        /// §13.2.6.4.14 and §13.2.6.4.15). Only covers p, td and tr as the current element.
        /// </summary>
        public static bool CanEndTagBeOmitted(string currentTagName, string tagName)
        {
            switch (currentTagName)
            {
                case "p":
                    return ShouldTagCloseParagraph(tagName);
                case "td":
                    return ShouldTagCloseTableCell(tagName);
                case "tr":
                    return ShouldTagCloseTableRow(tagName);
                default:
                    return false;
            }
        }

        // HTML §13.2.6.4.7, the start tags that close a p in button scope. table only does so in no-quirks
        // mode, which is assumed here.
        public static bool ShouldTagCloseParagraph(string tagName)
        {
            switch (tagName)
            {
                case "address":
                case "article":
                case "aside":
                case "blockquote":
                case "details":
                case "dialog":
                case "div":
                case "dl":
                case "fieldset":
                case "figcaption":
                case "figure":
                case "footer":
                case "form":
                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                case "header":
                case "hgroup":
                case "hr":
                case "main":
                case "menu":
                case "nav":
                case "ol":
                case "p":
                case "pre":
                case "search":
                case "section":
                case "table":
                case "ul":
                    return true;
                default:
                    return false;
            }
        }

        // HTML §13.2.6.4.15, only for td as the current element, an open th isn't closed.
        public static bool ShouldTagCloseTableCell(string tagName)
        {
            switch (tagName)
            {
                case "td":
                case "th":
                case "tr":
                    return true;
                default:
                    return false;
            }
        }

        public static bool ShouldTagCloseTableRow(string tagName)
        {
            return tagName == "tr";
        }

        /// <summary>
        /// Encode regular string into HTML encoded string.<br/>
        /// Handles &lt;, &gt;, "&amp;.
        /// </summary>
        /// <param name="str">the string to encode</param>
        /// <returns>encoded string</returns>
        public static string EncodeHtml(string str)
        {
            if (!string.IsNullOrEmpty(str))
            {
                for (int i = _encodeDecode.Length - 1; i >= 0; i--)
                {
                    str = str.Replace(_encodeDecode[i].Value, _encodeDecode[i].Key);
                }
            }
            return str;
        }
    }
}