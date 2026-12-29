using Bookmark_App.Models;

namespace Bookmark_App.DataAccess
{
    public interface IItemRepository
    {
        List<ListItem> GetAllByList(List list, Genre genreFilter, string sort, string titleSearch, ItemStatus status, int itemsPerPage, int currentPage);
        int GetItemCount(List list, Genre genreFilter, string titleSearch, ItemStatus status);
        Dictionary<ItemStatus, int> GetStatusCounts(List list, Genre? genreFilter, string? titleSearch);
        void UpdateRating(int id, decimal? rating);
        void UpdateStatus(int id, ItemStatus status);
        void UpdateProgress(int id, decimal current, decimal maximum);
        void Update(ListItem listItem);
        void Insert(ListItem listItem, int listId);
        void Delete(ListItem listItem);
    }
}