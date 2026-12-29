using Bookmark_App.Models;
using Bookmark_App.ViewModels;

namespace Bookmark_App.Tests;

public class ItemNumberInputTests
{
    [Theory]
    [InlineData("8,50", "8.5")]
    [InlineData("8.50", "8.5")]
    [InlineData("10.000", "10")]
    [InlineData("0,0", "0")]
    public void NormalizesDecimalSeparatorsAndTrailingZeros(string input, string expected)
    {
        Assert.True(ItemNumberInputs.TryNumber(input, out var number));
        Assert.Equal(expected, ItemNumberInputs.Format(number));
    }

    [Theory]
    [InlineData("Rating", "1,2.3", false)]
    [InlineData("Rating", "10.1", false)]
    [InlineData("Rating", "", true)]
    [InlineData("Amount", "", false)]
    [InlineData("Amount", "0,25", false)]
    [InlineData("Amount", "0.10", true)]
    [InlineData("Limit", "0,9", true)]
    [InlineData("Limit", "1", false)]
    public void InlineValidationMatchesEditorRules(string field, string input, bool valid)
    {
        Assert.Equal(valid, ItemNumberInputs.IsValid(field, input));
    }

    [Fact]
    public async Task ClearingBoundAmountDoesNotCreateAWpfValidationAdorner()
    {
        var check = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var inputs = new ItemNumberInputs(new ListItem());
                var box = new System.Windows.Controls.TextBox { DataContext = new { Numbers = inputs } };
                box.SetBinding(System.Windows.Controls.TextBox.TextProperty,
                    new System.Windows.Data.Binding("Numbers.Amount")
                    {
                        UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
                    });
                Assert.Equal("1", box.Text);
                Assert.Equal("0", inputs.Limit);
                box.Clear();
                Assert.Empty(inputs.Amount!);
                Assert.False(System.Windows.Controls.Validation.GetHasError(box));
                Assert.Contains("Increment amount is required", inputs.ValidateAndApply(new ListLabels()));
                check.SetResult();
            }
            catch (Exception ex) { check.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await check.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ClearingAmountReportsBothErrorsAndDoesNotSaveDefault(string blank)
    {
        var item = new ListItem { title = blank };
        var inputs = new ItemNumberInputs(item) { Amount = blank, Maximum = "22" };
        var errors = inputs.ValidateAndApply(new ListLabels());
        Assert.Contains("Title is required", errors);
        Assert.Contains("Increment amount is required", errors);
        Assert.Equal(0m, item.progressMax);
        item.title = "Example";
        Assert.Contains("Increment amount is required", inputs.ValidateAndApply(new ListLabels()));
        inputs.Amount = "0.5";
        Assert.Empty(inputs.ValidateAndApply(new ListLabels()));
        Assert.Equal(0.5m, item.IncrementAmount);
        Assert.Equal(22m, item.progressMax);
    }

    [Fact]
    public void ReportsMalformedValuesTogetherWithRangeAndMissingErrors()
    {
        var labels = new ListLabels();
        labels.Set("Progress", "Chapters");
        var item = new ListItem { title = "Example", rating = 8, IncrementLimit = 0.3m };
        var inputs = new ItemNumberInputs(item)
        {
            Current = "abc", Maximum = "1.2.3", Rating = "11", Amount = "0.25", Limit = ""
        };
        var errors = inputs.ValidateAndApply(labels);
        Assert.Contains("Current Chapters must be a number", errors);
        Assert.Contains("Max Chapters must be a number", errors);
        Assert.Contains("Rating must", errors);
        Assert.Contains("Increment amount must be between", errors);
        Assert.Contains("Increment limit is required", errors);
        Assert.Equal(8m, item.rating);
        Assert.Equal(0.3m, item.IncrementLimit);
    }

    [Fact]
    public void MalformedAmountCannotSilentlyUsePreviousValue()
    {
        var item = new ListItem { title = "Example", IncrementAmount = 0.7m };
        var inputs = new ItemNumberInputs(item) { Amount = "oops" };
        Assert.Contains("Increment amount must be a number", inputs.ValidateAndApply(new ListLabels()));
        inputs.Amount = "1.0";
        inputs.Limit = "0.0";
        Assert.Empty(inputs.ValidateAndApply(new ListLabels()));
        Assert.Equal(1m, item.IncrementAmount);
        Assert.Equal(0m, item.IncrementLimit);
        Assert.Null(item.rating);
    }
}
