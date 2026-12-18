using Bookmark_App.Models;

namespace Bookmark_App.DataAccess
{
    public interface IThemeRepository
    {
        List<Theme> GetAll();
        bool NameExists(string name);
        int Insert(Theme theme);
        void UpdateColors(Theme theme);
        void Delete(Theme theme);
    }
}
