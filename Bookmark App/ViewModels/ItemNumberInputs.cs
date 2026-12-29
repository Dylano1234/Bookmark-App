using Bookmark_App.Models;
using Bookmark_App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;

namespace Bookmark_App.ViewModels;

// Preserve the exact input until Save, including blanks and partially typed decimals.
public sealed partial class ItemNumberInputs(ListItem item) : ObservableObject
{
    public string Current { get; set; } = item.progressCurrent.ToString(CultureInfo.InvariantCulture);
    [ObservableProperty]
    private string maximum = item.progressMax.ToString(CultureInfo.InvariantCulture);
    public string? Rating { get; set; } = item.rating?.ToString(CultureInfo.InvariantCulture);
    public string? Amount { get; set; } = item.IncrementAmount?.ToString(CultureInfo.InvariantCulture);
    public string? Limit { get; set; } = item.IncrementLimit?.ToString(CultureInfo.InvariantCulture);

    internal static bool TryNumber(string input, out decimal value)
    {
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(input, style, CultureInfo.InvariantCulture, out value) ||
               decimal.TryParse(input, style, CultureInfo.CurrentCulture, out value);
    }

    internal bool Matches(ListItem original)
    {
        static bool Same(string? text, decimal? number) => string.IsNullOrWhiteSpace(text)
            ? number == null : TryNumber(text.Trim(), out var parsed) && parsed == number;
        return Same(Current, original.progressCurrent) && Same(Maximum, original.progressMax) &&
               Same(Rating, original.rating) && Same(Amount, original.IncrementAmount) && Same(Limit, original.IncrementLimit);
    }

    internal string ValidateAndApply(ListLabels labels)
    {
        var errors = ItemService.ValidateTitleAndGenres(item);
        var current = Parse(Current, labels.CurrentProgress);
        var max = Parse(Maximum, labels.MaxProgress);
        var rating = Parse(Rating, "Rating");
        var amount = Parse(Amount, "Increment amount", required: true);
        var limit = Parse(Limit, "Increment limit", required: true);
        errors += ItemService.ValidateRanges(rating, amount, limit);
        if (errors.Length != 0) return errors;

        item.progressCurrent = current ?? 0;
        item.progressMax = max ?? 0;
        item.rating = rating;
        item.IncrementAmount = amount;
        item.IncrementLimit = limit;
        return string.Empty;

        decimal? Parse(string? text, string name, bool required = false)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                if (required) errors += ValidationResult.Required(name);
                return null;
            }

            // Accept the displayed decimal point and the user's local separator, without grouping.
            if (TryNumber(text.Trim(), out var value))
                return value;

            errors += $"- {name} must be a number.\n";
            return null;
        }
    }
}
