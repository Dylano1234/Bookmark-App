using System.Windows.Controls;
using System.Windows;
using Bookmark_App.ViewModels;

namespace Bookmark_App.Views
{
    /// <summary>
    /// Interaction logic for ListItemDetailView.xaml
    /// </summary>
    public partial class ListItemDetailView : UserControl
    {
        public ListItemDetailView()
        {
            InitializeComponent();
            foreach (var (box, fieldName) in NumericFields)
            {
                box.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    if (box.IsKeyboardFocused) return;
                    e.Handled = true;
                    box.Focus();
                };
                box.GotKeyboardFocus += (_, _) => box.SelectAll();
                box.TextChanged += (_, _) => box.ClearValue(ForegroundProperty);
                box.LostKeyboardFocus += (_, _) =>
                {
                    if (ItemNumberInputs.TryNumber(box.Text.Trim(), out var value))
                        box.SetCurrentValue(TextBox.TextProperty, ItemNumberInputs.Format(value));
                    ValidateField(box, fieldName);
                };
            }
        }

        private (TextBox, string)[] NumericFields =>
        [
            (CurrentInput, nameof(ItemNumberInputs.Current)),
            (MaximumInput, nameof(ItemNumberInputs.Maximum)),
            (RatingInput, nameof(ItemNumberInputs.Rating)),
            (IncrementAmountInput, nameof(ItemNumberInputs.Amount)),
            (IncrementLimitInput, nameof(ItemNumberInputs.Limit))
        ];

        private static bool ValidateField(TextBox box, string fieldName)
        {
            if (ItemNumberInputs.IsValid(fieldName, box.Text)) return true;
            box.SetResourceReference(ForegroundProperty, "Theme.Danger");
            return false;
        }

        internal Control FirstInvalidField()
        {
            if (string.IsNullOrWhiteSpace(ItemTitleInput.Text)) return ItemTitleInput;
            foreach (var (box, fieldName) in NumericFields)
                if (!ValidateField(box, fieldName)) return box;
            var seen = new HashSet<int>();
            foreach (var box in new[] { GenreInput1, GenreInput2, GenreInput3, GenreInput4, GenreInput5, GenreInput6 })
                if (box.SelectedItem is Models.Genre genre && genre.id != -1 && !seen.Add(genre.id))
                    return box;
            return ItemTitleInput;
        }
    }
}
