using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace OBE.UI
{
    /// <summary>
    /// Design system: renders an icon from the Lucide sprite (Views/Shared/_IconSprite.cshtml, included once by _Layout).
    /// Presentation only. Icons are decorative (aria-hidden); the control that holds an icon carries the accessible name.
    /// </summary>
    public static partial class IconHtmlHelperExtensions
    {
        [GeneratedRegex("^[a-z0-9-]+$")]
        private static partial Regex IconNamePattern();

        /// <param name="name">Lucide icon name, e.g. "book-open" (must exist in the sprite).</param>
        /// <param name="size">"sm" (16px, default), "md" (18px), "lg" (20px) or "xl" (32px).</param>
        /// <param name="directional">True for icons that point in a reading direction (chevrons, arrows, sign-out): mirrored in RTL.</param>
        /// <param name="cssClass">Optional extra classes.</param>
        public static IHtmlContent Icon(this IHtmlHelper html, string name, string size = "sm", bool directional = false, string? cssClass = null)
        {
            if (!IconNamePattern().IsMatch(name))
            {
                throw new ArgumentException("Icon names contain only lowercase letters, digits and hyphens.", nameof(name));
            }

            var classes = "ui-icon";
            if (size is "md" or "lg" or "xl")
            {
                classes += " ui-icon--" + size;
            }
            if (directional)
            {
                classes += " ui-icon--dir";
            }
            if (!string.IsNullOrWhiteSpace(cssClass))
            {
                classes += " " + cssClass;
            }

            var svg = new TagBuilder("svg");
            svg.AddCssClass(classes);
            svg.Attributes["aria-hidden"] = "true";
            svg.Attributes["focusable"] = "false";
            var use = new TagBuilder("use");
            use.Attributes["href"] = "#i-" + name;
            svg.InnerHtml.AppendHtml(use);
            return svg;
        }
    }
}
