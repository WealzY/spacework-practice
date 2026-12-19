namespace SpaceWork.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new CatalogForm(FindDatabase()));
    }

    private static string FindDatabase()
    {
        var localDatabase = Path.Combine(AppContext.BaseDirectory, "spacework.db");
        if (File.Exists(localDatabase))
        {
            return localDatabase;
        }

        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SpaceWork.sln")) && folder.Parent is not null)
            {
                return Path.Combine(folder.Parent.FullName, "База данных", "spacework.db");
            }
        }

        return localDatabase;
    }
}
