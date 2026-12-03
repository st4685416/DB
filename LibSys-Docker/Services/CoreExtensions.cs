using System.Text.RegularExpressions;

namespace LibSysWeb.Services;

public static class CoreExtensions
{
    private static readonly Regex PersonNameRegex = new(
        @"^[a-zA-Zа-яА-ЯіїєґІЇЄҐ'\u02BC\u2019 \-]+$",
        RegexOptions.Compiled);

    private static readonly Regex AuthorNameRegex = new(
        @"^[a-zA-Zа-яА-ЯіїєґІЇЄҐ'\u02BC\u2019.\- ]+$",
        RegexOptions.Compiled);

    private static readonly Regex HasLetterRegex = new(
        @"[a-zA-Zа-яА-ЯіїєґІЇЄҐ]",
        RegexOptions.Compiled);

    public static bool ContainsAllSearchTerms(this string? source, string? searchQuery)
    {
        if (string.IsNullOrWhiteSpace(searchQuery)) return true;
        if (string.IsNullOrWhiteSpace(source)) return false;

        var terms = searchQuery.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        return terms.All(term => source.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Перевіряє коректність ПІБ читача або працівника (літери, пробіли, дефіси, апострофи ' ʼ ’).</summary>
    public static bool IsValidPersonName(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && PersonNameRegex.IsMatch(value)
        && HasLetterRegex.IsMatch(value);

    /// <summary>Перевіряє коректність ПІБ автора (літери, пробіли, дефіси, апострофи ' ʼ ’, крапка для ініціалів).</summary>
    public static bool IsValidAuthorName(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && AuthorNameRegex.IsMatch(value)
        && HasLetterRegex.IsMatch(value);

    /// <summary>Повертає поточну дату у часовому поясі Europe/Kyiv для узгодження з клієнтською датою браузера та CHECK-обмеженнями БД.</summary>
    public static DateOnly GetKyivToday()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                var tzWin = TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");
                return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tzWin));
            }
            catch
            {
                return DateOnly.FromDateTime(DateTime.UtcNow.AddHours(2));
            }
        }
    }
}
