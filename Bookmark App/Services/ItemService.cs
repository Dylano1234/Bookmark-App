using Bookmark_App.DataAccess;
using Bookmark_App.Models;

namespace Bookmark_App.Services
{
    public class ItemService
    {
        private readonly IItemRepository _itemRepo;
        //private readonly Services.ImageService _imageService;
        public ItemService(IItemRepository itemRepo)
        {
            _itemRepo = itemRepo;

        }

        public List<Models.ListItem> GetAllItemsByList(Models.List list, Genre genreFilter, string sort, string titleSearch, ItemStatus status, int itemsPerPage, int currentPage)
        {
            return _itemRepo.GetAllByList(list, genreFilter, sort, titleSearch, status, itemsPerPage, currentPage);
        }

        /// <summary>
        /// Updates a ListItem after validation. Validation is enforced before any update occurs.
        /// </summary>
        /// <returns>ValidationResult indicating success or failure with error messages.</returns>
        public ValidationResult UpdateItem(Models.ListItem listItem)
        {
            // Validate first
            string validationErrors = ValidateListItem(listItem);
            if (!string.IsNullOrEmpty(validationErrors))
            {
                return ValidationResult.Failure(validationErrors);
            }

            if(listItem.coverImage != null)
            {
                listItem.coverImage = ImageService.ResizeImage(listItem.coverImage, 250, 250, 85);
            }
            
            _itemRepo.Update(listItem);
            return ValidationResult.Success();
        }

        /// <summary>
        /// Adds a new ListItem after validation. Validation is enforced before any insertion occurs.
        /// </summary>
        /// <returns>ValidationResult indicating success or failure with error messages.</returns>
        public ValidationResult AddItem(Models.ListItem listItem, int listid)
        {
            // Validate first
            string validationErrors = ValidateListItem(listItem);
            if (!string.IsNullOrEmpty(validationErrors))
            {
                return ValidationResult.Failure(validationErrors);
            }

            if (listItem.coverImage != null)
            {
                listItem.coverImage = ImageService.ResizeImage(listItem.coverImage, 250, 250, 85);
            }
            _itemRepo.Insert(listItem, listid);
            return ValidationResult.Success();
        }

        public void DeleteItem(Models.ListItem listItem)
        {
            _itemRepo.Delete(listItem);
        }

        public Dictionary<ItemStatus, int> GetStatusCounts(List list, Genre? genreFilter, string? titleSearch) =>
            _itemRepo.GetStatusCounts(list, genreFilter, titleSearch);

        internal void UpdateRating(ListItem item, decimal? rating)
        {
            _itemRepo.UpdateRating(item.id, rating);
            item.rating = rating;
        }

        public void UpdateStatus(int id, ItemStatus status)
        {
            if (status == ItemStatus.All || !Enum.IsDefined(status))
                throw new ArgumentOutOfRangeException(nameof(status));
            _itemRepo.UpdateStatus(id, status);
        }

        public void UpdateProgress(int id, decimal current, decimal maximum) =>
            _itemRepo.UpdateProgress(id, current, maximum);

        public int GetItemCount(Models.List list, Genre genreFilter, string titleSearch, ItemStatus status)
        {
            return _itemRepo.GetItemCount(list, genreFilter, titleSearch, status);
        }

        /// <summary>
        /// Validates a ListItem before saving. Returns validation errors if any.
        /// </summary>
        /// <returns>Empty string if valid, otherwise contains error messages separated by newlines.</returns>
        public string ValidateListItem(Models.ListItem item)
        {
            var errors = ValidateTitleAndGenres(item);
            if (item.IncrementAmount == null) errors += ValidationResult.Required("Increment amount");
            if (item.IncrementLimit == null) errors += ValidationResult.Required("Increment limit");
            return errors + ValidateRanges(item.rating, item.IncrementAmount, item.IncrementLimit);
        }

        internal static string ValidateTitleAndGenres(Models.ListItem item)
        {
            string errorMessage = string.Empty;

            // Check for empty title
            if (string.IsNullOrWhiteSpace(item.title))
            {
                errorMessage += ValidationResult.Required("Title");
            }

            // Check for duplicate genres
            bool hasDuplicate = item.genres
                .Where(g => g != null && g.id != -1)
                .GroupBy(g => g.id)
                .Any(group => group.Count() > 1);

            if (hasDuplicate)
            {
                errorMessage += "- Duplicate genres selected.\n";
            }

            return errorMessage;
        }

        internal static string ValidateRanges(decimal? rating, decimal? amount, decimal? limit)
        {
            var errorMessage = string.Empty;
            // Check rating range (0 is valid as "no rating", but if set must be 1-10)
            if (rating != 0 && (rating < 1 || rating > 10))
            {
                errorMessage += "- Rating must either be 0 or between 1 and 10.\n";
            }

            if (amount is decimal step && (step < 0.1m || step > 1m || step != decimal.Round(step, 1)))
                errorMessage += "- Increment amount must be between 0.1 and 1.0 with a maximum of one decimal place.\n";

            if (limit is decimal cap && (cap < 0m || cap > 0.9m || cap != decimal.Round(cap, 1)))
                errorMessage += "- Increment limit must be between 0.0 and 0.9 with a maximum of one decimal place.\n";

            return errorMessage;
        }
    }
}
