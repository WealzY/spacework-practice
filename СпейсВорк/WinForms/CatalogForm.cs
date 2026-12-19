using Microsoft.Data.Sqlite;
using SpaceWork.Data;

namespace SpaceWork.WinForms;

/// <summary>Показывает рабочие места и переговорные с их тарифами.</summary>
public sealed partial class CatalogForm : Form
{
    private readonly string _databasePath = "";

    public CatalogForm()
    {
        InitializeComponent();
    }

    internal CatalogForm(string databasePath) : this()
    {
        _databasePath = databasePath;
        Shown += LoadCatalog;
    }

    private async void LoadCatalog(object? sender, EventArgs e)
    {
        if (!File.Exists(_databasePath))
        {
            _status.Text = "База spacework.db не найдена.";
            return;
        }

        try
        {
            var catalog = new CatalogRepository(_databasePath);
            var spaces = await catalog.GetSpacesAsync(CancellationToken.None);
            if (IsDisposed)
            {
                return;
            }

            foreach (var space in spaces)
            {
                _places.Rows.Add(
                    space.Name,
                    space.Kind == "desk" ? "Рабочее место" : "Переговорная",
                    space.Capacity,
                    space.RateName,
                    space.HourlyPriceKopecks / 100m);
            }

            _status.Text = $"Мест в каталоге: {_places.Rows.Count}";
        }
        catch (SqliteException)
        {
            if (!IsDisposed)
            {
                _status.Text = "Не удалось прочитать каталог из SQLite.";
            }
        }
    }
}
