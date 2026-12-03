using System.Globalization;

namespace Shared.Contracts.Formatting;

public static class Plural
{
    public static string Count(int count, string one, string? many = null) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + Word(count, one, many);

    public static string Word(int count, string one, string? many = null) =>
        count == 1 ? one : many ?? one + "s";
}
