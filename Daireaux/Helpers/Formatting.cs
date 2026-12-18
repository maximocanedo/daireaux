using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Daireaux.Helpers
{
    public enum DueState
    {
        None,
        Ok,
        Soon,
        Overdue,
        Never
    }

    public static class Formatting
    {
        public const int DueSoonDays = 5;
        static readonly CultureInfo Culture = new CultureInfo("es-AR");

        public static string Amount(double value)
        {
            return value.ToString("0.##", Culture);
        }

        /// <summary>Acepta "1,5" o "1.5".</summary>
        public static bool TryParseAmount(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            return double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public static DateTime? ParseDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            DateTime result;
            string[] formats = { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss" };
            if (DateTime.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                return result;
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                return result;
            return null;
        }

        static bool IsNever(DateTime date)
        {
            // Grocy usa 2999-12-31 para "nunca vence".
            return date.Year >= 2999;
        }

        public static DueState GetDueState(string value)
        {
            var date = ParseDate(value);
            if (date == null) return DueState.None;
            if (IsNever(date.Value)) return DueState.Never;
            var days = (date.Value.Date - DateTime.Today).TotalDays;
            if (days < 0) return DueState.Overdue;
            if (days <= DueSoonDays) return DueState.Soon;
            return DueState.Ok;
        }

        public static string DueText(string value)
        {
            var date = ParseDate(value);
            if (date == null) return string.Empty;
            if (IsNever(date.Value)) return "Nunca vence";
            var days = (int)Math.Round((date.Value.Date - DateTime.Today).TotalDays);
            string relative;
            if (days == 0) relative = "hoy";
            else if (days == 1) relative = "mañana";
            else if (days == -1) relative = "ayer";
            else if (days > 1) relative = "en " + days + " días";
            else relative = "hace " + (-days) + " días";
            return ShortDate(value) + " (" + relative + ")";
        }

        public static string ShortDate(string value)
        {
            var date = ParseDate(value);
            if (date == null) return string.Empty;
            if (IsNever(date.Value)) return "nunca";
            return date.Value.ToString("d MMM yyyy", Culture);
        }

        public static string ToApiDate(DateTimeOffset date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string Money(double? value)
        {
            if (!value.HasValue) return "—";
            return value.Value.ToString("0.00", Culture);
        }

        public static string StripHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return string.Empty;
            var text = Regex.Replace(html, "<[^>]+>", " ");
            text = text.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }
    }
}
