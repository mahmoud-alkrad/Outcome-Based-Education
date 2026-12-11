using Microsoft.AspNetCore.Mvc.Rendering;

namespace OBE.UI
{
    /// <summary>
    /// Interface language (English LTR / Arabic RTL) for the presentation layer only.
    /// The choice is a plain preference cookie written by the language switch in the page (wwwroot/js/obe-ui.js);
    /// it has no effect on authentication, authorization, data or validation. No middleware is involved.
    /// </summary>
    public static class UiLanguage
    {
        public const string CookieName = "obe-ui-lang";

        public static bool IsArabic(HttpContext? context) =>
            context != null
            && context.Request.Cookies.TryGetValue(CookieName, out var value)
            && string.Equals(value, "ar", StringComparison.Ordinal);

        public static string Code(HttpContext? context) => IsArabic(context) ? "ar" : "en";

        public static string Direction(HttpContext? context) => IsArabic(context) ? "rtl" : "ltr";
    }

    public static class UiTextHtmlHelperExtensions
    {
        /// <summary>Interface text in the current language: @Html.T("Programs", "البرامج"). Razor HTML-encodes the result.</summary>
        public static string T(this IHtmlHelper html, string english, string arabic) =>
            UiLanguage.IsArabic(html.ViewContext.HttpContext) ? arabic : english;

        public static bool IsArabicUi(this IHtmlHelper html) => UiLanguage.IsArabic(html.ViewContext.HttpContext);

        public static string UiLang(this IHtmlHelper html) => UiLanguage.Code(html.ViewContext.HttpContext);

        public static string UiDir(this IHtmlHelper html) => UiLanguage.Direction(html.ViewContext.HttpContext);
    }
}
