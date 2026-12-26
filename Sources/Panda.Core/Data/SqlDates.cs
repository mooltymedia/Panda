using System.Globalization;

namespace Panda.Core.Data;

internal static class SqlDates
{
    private const string Format = "yyyy-MM-dd";

    public static string ToSql(DateOnly date) => date.ToString(Format, CultureInfo.InvariantCulture);

    public static DateOnly FromSql(string value) => DateOnly.ParseExact(value, Format, CultureInfo.InvariantCulture);
}
