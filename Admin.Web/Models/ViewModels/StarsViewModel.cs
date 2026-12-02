using System.Globalization;

namespace Admin.Web.Models.ViewModels;

public sealed record StarsViewModel(double Value, bool Large = false)
{
    public const int MaxStars = 5;

    public string Glyphs => new('★', MaxStars);

    public double Shown => double.IsNaN(Value) ? 0 : Math.Clamp(Value, 0, MaxStars);

    public string FillWidth => Math.Round(Shown / MaxStars * 100, 1).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    public string Label => $"{Shown.ToString("0.#", CultureInfo.InvariantCulture)} out of {MaxStars} stars";
}
