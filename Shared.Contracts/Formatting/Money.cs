using System.Globalization;

namespace Shared.Contracts.Formatting;

public static class Money
{
    public static string Format(decimal amount) =>
        "$" + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
}
