using System.IO;

namespace Bookmark_App.DataAccess
{
    public static class ScrapingConfigInitializer
    {
        private const string TemplateJson = """
            {
              "name": "Config Template",
              "fields": {
                "title": {
                  "selector": "",
                  "attribute": null
                },
                "image": {
                  "selector": "",
                  "attribute": "src"
                },
                "latestChapter": {
                  "selector": "",
                  "attribute": null
                },
                "genres": {
                  "mode": "multiple",
                  "selector": "",
                  "selectors": []
                }
              }
            }
            """;

        public static void Initialize()
        {
            var templatePath = Path.Combine(AppDataConfig.ScrapingConfigDirectory, "template.json");
            if (!File.Exists(templatePath))
            {
                File.WriteAllText(templatePath, TemplateJson + Environment.NewLine);
            }
        }
    }
}
