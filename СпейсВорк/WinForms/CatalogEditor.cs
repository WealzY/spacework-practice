using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal sealed class CatalogEditor : UserControl
{
    private readonly Session _session;
    private readonly DataGridView _places = Ui.Table("managePlaces", "Места",
        ("Место", 25), ("Тип", 25), ("Чел.", 12), ("Тариф", 25), ("X", 9), ("Y", 9));
    private readonly DataGridView _rates = Ui.Table("rates", "Тарифы", ("Название", 60), ("Цена за час", 40));

    internal CatalogEditor(Session session)
    {
        Name = "catalogEditor";
        _session = session;
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(Ui.Stack(1, Ui.Label("Места", true), _places, Ui.Row(
            Ui.Button("addSpace", "Добавить место", () => EditSpace(null)),
            Ui.Button("editSpace", "Изменить", () => EditSpace(_places.Selected<Space>())))), 0, 0);
        body.Controls.Add(Ui.Stack(1, Ui.Label("Тарифы", true), _rates, Ui.Row(
            Ui.Button("addRate", "Добавить тариф", () => EditRate(null)),
            Ui.Button("editRate", "Изменить", () => EditRate(_rates.Selected<Rate>())))), 1, 0);
        Controls.Add(Ui.Stack(0, body, Ui.Row(
            Ui.Button("import", "Импорт из JSON", Import),
            Ui.Button("backup", "Резервная копия базы", Backup),
            Ui.Button("refreshCatalog", "Обновить", Reload))));
    }

    internal void Reload()
    {
        _rates.Rows.Clear();
        foreach (var rate in _session.Rates())
            _rates.Add(rate, rate.Name, Ui.Price(rate.HourlyPriceKopecks));
        _places.Rows.Clear();
        var today = Ui.MoscowNow.Date;
        foreach (var space in _session.Spaces(today, today.AddDays(1)))
        {
            var kind = space.Kind == "desk" ? "Рабочее место" : "Переговорная";
            _places.Add(space, space.Name, kind, space.Capacity, space.RateName, space.MapX, space.MapY);
        }
    }

    private void EditRate(Rate? rate)
    {
        var name = EditorDialog.TitleField(rate?.Name);
        var price = EditorDialog.Number("price", rate?.HourlyPriceKopecks / 100m ?? 0, 0, 1000000, 2);
        using var dialog = new EditorDialog(rate == null ? "Новый тариф" : "Изменить тариф",
            () => _session.SaveRate(new Rate(rate?.Id ?? 0, name.Text, (long)(price.Value * 100))),
            ("Название", name), ("Рублей за час", price));
        if (dialog.ShowDialog(this) == DialogResult.OK)
            Reload();
    }

    private void EditSpace(Space? space)
    {
        var rates = _session.Rates();
        if (rates.Count == 0)
            throw new PracticeException("Сначала добавьте тариф.");
        var title = EditorDialog.TitleField(space?.Name);
        var kind = Ui.Combo("spaceKind", "Тип", 295, "Рабочее место", "Переговорная");
        kind.SelectedIndex = space?.Kind == "meeting_room" ? 1 : 0;
        var capacity = EditorDialog.Number("capacity", space?.Capacity ?? 1, 1, int.MaxValue);
        var x = EditorDialog.Number("mapX", (decimal)(space?.MapX ?? 50), 0, 100, 2);
        var y = EditorDialog.Number("mapY", (decimal)(space?.MapY ?? 50), 0, 100, 2);
        var tariff = Ui.Combo("rate", "Тариф", 295, rates.Select(item => item.Name).ToArray());
        tariff.SelectedIndex = Math.Max(0, rates.FindIndex(item => item.Id == space?.RateId));
        using var dialog = new EditorDialog(space == null ? "Новое место" : "Изменить место",
            () => _session.SaveSpace(space?.Id ?? 0, title.Text, kind.SelectedIndex == 0 ? "desk" : "meeting_room",
                (int)capacity.Value, (double)x.Value, (double)y.Value, rates[tariff.SelectedIndex].Id),
            ("Название", title), ("Тип", kind), ("Вместимость", capacity), ("Тариф", tariff),
            ("X от левого края, %", x), ("Y от верхнего края, %", y));
        if (dialog.ShowDialog(this) == DialogResult.OK)
            Reload();
    }

    private void Import()
    {
        using var file = new OpenFileDialog { Filter = "Каталог JSON|*.json", Title = "Импорт мест и тарифов" };
        if (file.ShowDialog(this) != DialogResult.OK)
            return;
        if (MessageBox.Show(this, "Записи с совпадающими названиями будут обновлены. Продолжить?",
                "Импорт каталога", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        var result = _session.Import(File.ReadAllText(file.FileName));
        Reload();
        MessageBox.Show(this, $"Обработано тарифов — {result.Rates}, мест — {result.Spaces}.", "Импорт завершён");
    }

    private void Backup()
    {
        using var file = new SaveFileDialog
        {
            Filter = "База SQLite|*.db",
            FileName = $"SpaceWork_{DateTime.Now:yyyyMMdd_HHmmss}.db",
            Title = "Создать новую резервную копию",
            OverwritePrompt = false
        };
        if (file.ShowDialog(this) != DialogResult.OK)
            return;
        _session.Backup(file.FileName);
        MessageBox.Show(this, "Копия базы создана.", "СпейсВорк");
    }
}
