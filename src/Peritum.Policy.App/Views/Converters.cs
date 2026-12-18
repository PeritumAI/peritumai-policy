using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Peritum.Policy.App.Views;

public sealed class BoolVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is true;
        if (Invert)
            flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Visible ^ Invert;
}

public sealed class PageVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var page = value as string ?? "";
        var expected = parameter as string ?? "";
        return string.Equals(page, expected, StringComparison.Ordinal) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class CompanyChipsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Services.CompanyCard card || !card.HasRun)
            return Array.Empty<ViewModels.ChipModel>();
        var chips = new List<ViewModels.ChipModel>();
        if (card.Prohibited > 0)
            chips.Add(new ViewModels.ChipModel(Count(card.Prohibited, "prohibited", "prohibited"), "danger", ViewModels.Glyphs.Blocked));
        if (card.HighRisk > 0)
            chips.Add(new ViewModels.ChipModel(Count(card.HighRisk, "high-risk", "high-risk"), "warning", ViewModels.Glyphs.Warning));
        if (card.NeedsReview > 0)
            chips.Add(new ViewModels.ChipModel(Count(card.NeedsReview, "needs review", "need review"), "accent", ViewModels.Glyphs.Help));
        return chips;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static string Count(int value, string one, string many)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        return value == 1 ? text + " " + one : text + " " + many;
    }
}

public sealed class StarConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var number = value switch
        {
            int i => i,
            _ => 0
        };
        return new GridLength(Math.Max(0, number), GridUnitType.Star);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
