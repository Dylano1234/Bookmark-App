using Bookmark_App.Services;
using Bookmark_App.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Bookmark_App.ViewModels
{
    public partial class ListCreationViewModel : ObservableObject
    {
        public sealed record LabelField(string Key, string DefaultName)
        {
            public string? Value { get; set; }
        }

        public LabelField[] Fields { get; private set; } = [];

        internal void LoadLabels(ListLabels labels)
        {
            ItemStatus[] statuses = [ItemStatus.All, ItemStatus.InProgress, ItemStatus.Completed,
                ItemStatus.OnHold, ItemStatus.Dropped, ItemStatus.Planning];
            Fields = [new(nameof(ListLabels.Progress), "Progress"),
                .. statuses.Select(status => new LabelField(status.ToString(), ListLabels.DefaultStatus(status)))];
            foreach (var field in Fields)
                field.Value = labels.Override(field.Key);
            OnPropertyChanged(nameof(Fields));
        }

        internal bool HasUnsavedChanges =>
            (ListTitle?.Trim() ?? "") != (CurrentList?.title ?? "") ||
            !CoverImageData.AsSpan().SequenceEqual(CurrentList?.coverImage) ||
            Fields.Any(label => (label.Value?.Trim() ?? "") != (CurrentList?.Labels.Override(label.Key) ?? ""));

        private Byte[]? _coverPreview;
        private string? _listTitle;

        public string? ListTitle
        {
            get => _listTitle;
            set
            {
                if (SetProperty(ref _listTitle, value))
                {
                    // update command enabled state when title changes
                    (SaveListCommand as RelayCommand)?.NotifyCanExecuteChanged();
                }
            }
        }

        private bool _isNewList;
        public bool IsNewList
        {
            get => _isNewList;
            set => SetProperty(ref _isNewList, value);
        }
        private string _windowTitle;
        public string WindowTitle
        {
            get => _windowTitle;
            set => SetProperty(ref _windowTitle, value);
        }
        private Models.List? _currentList;
        public Models.List? CurrentList
        {
            get => _currentList;
            set => SetProperty(ref _currentList, value);
        }

        public byte[]? CoverImageData { get;  set; }

        public byte[]? CoverPreview
        {
            get => _coverPreview;
            set => SetProperty(ref _coverPreview, value);
        }

        public MainViewModel MainViewModel { get; }

        public ICommand SelectImageCommand { get; }
        public ICommand SaveListCommand { get; }
        public ICommand DeleteListCommand { get; }
        public ICommand RemoveImageCommand { get; }
        public ICommand GetImageFromClipboardCommand { get; }

        public ListCreationViewModel(MainViewModel mainViewModel)
        {
            SelectImageCommand = new RelayCommand(SelectImage);
            SaveListCommand = new RelayCommand(SaveList);
            DeleteListCommand = new AsyncRelayCommand(DeleteList);
            RemoveImageCommand = new RelayCommand(RemoveImage);
            GetImageFromClipboardCommand = new RelayCommand(GetImageFromClipboard);
            MainViewModel = mainViewModel;
        }

        private void SelectImage()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Choose a cover image",
                Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Multiselect = false
            };

            if (dlg.ShowDialog() == true)
            {
                var bytes = File.ReadAllBytes(dlg.FileName);
                CoverImageData = bytes;
                CoverPreview = bytes;
            }
        }

        private void SaveList()
        {
            var listService = new ListService(new DataAccess.ListRepository(), new DataAccess.ItemRepository());
            
            var title = ListTitle?.Trim() ?? string.Empty;
            var labels = new ListLabels();
            foreach (var field in Fields) labels.Set(field.Key, field.Value);
            ValidationResult result;
            if (IsNewList)
            {
                result = listService.CreateList(title, CoverImageData, out _, labels);
            }
            else
            {
                result = listService.UpdateList(CurrentList, title, CoverImageData, labels);
            }

            if (!result.IsSuccess)
            {
                AppDialog.ShowValidationErrors(result.ErrorMessage);
                return;
            }

            ListTitle = string.Empty;
            CoverImageData = null;
            CoverPreview = null;
            MainViewModel.CloseCreateList(committed: true);
        }

        private async Task DeleteList()
        {
            if (CurrentList == null) return;
            var count = MainViewModel.CountListItems(CurrentList);
            var result = await AppDialog.ShowAsync(
                $"Deleting “{CurrentList.title}” will also delete {count} {(count == 1 ? "item" : "items")}. This cannot be undone.",
                "Delete list?", MessageBoxImage.Warning, new DialogAction("Delete list", Destructive: true));

            if (!result)
            {
                return;
            }
            var listService = new ListService(new DataAccess.ListRepository(), new DataAccess.ItemRepository());
            listService.DeleteList(CurrentList);
            MainViewModel.ForgetList(CurrentList.id);
            ListTitle = string.Empty;
            CoverImageData = null;
            CoverPreview = null;
            MainViewModel.CloseCreateList(committed: true);
        }
        private void RemoveImage()
        {
            CoverImageData = null;
            CoverPreview = null;
        }
        private void GetImageFromClipboard()
        {
            if (Clipboard.ContainsImage())
            {
                var bitmapSource = Clipboard.GetImage();

                JpegBitmapEncoder encoder = new JpegBitmapEncoder();
                encoder.QualityLevel = 100;
                byte[] bit = new byte[0];
                using (MemoryStream stream = new MemoryStream())
                {
                    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                    encoder.Save(stream);
                    bit = stream.ToArray();
                    stream.Close();
                }
                CoverPreview = bit;
                CoverImageData = bit;

            }
            else
            {
                AppDialog.Show("Clipboard does not contain an image.", "No Image in Clipboard", MessageBoxImage.Warning);
            }
        }
    }
}
