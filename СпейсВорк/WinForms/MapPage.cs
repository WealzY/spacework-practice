using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal sealed class MapPage : UserControl
{
    private readonly Session _session;
    private readonly DateTimePicker _start = TimeInput("start", "Начало бронирования");
    private readonly DateTimePicker _end = TimeInput("end", "Конец бронирования");
    private readonly TextBox _search = new()
    {
        Name = "search", PlaceholderText = "Место или тариф", AccessibleName = "Поиск", Width = 150,
        Anchor = AnchorStyles.Left
    };
    private readonly ComboBox _kind = Ui.Combo("kind", "Тип места", 148, "Все типы", "Рабочие места", "Переговорные");
    private readonly ComboBox _order = Ui.Combo("order", "Сортировка", 170,
        "По названию", "Сначала дешевле", "Сначала дороже", "По вместимости");
    private readonly CheckBox _free = new()
    {
        Name = "freeOnly", Text = "Только свободные", Anchor = AnchorStyles.Left, AutoSize = true
    };
    private readonly NumericUpDown _seats = new()
    {
        Name = "seats", AccessibleName = "Минимум мест", Minimum = 1, Maximum = 1000,
        Width = 66, Anchor = AnchorStyles.Left
    };
    private readonly DataGridView _places = Ui.Table("places", "Каталог мест",
        ("Место", 35), ("Чел.", 17), ("₽/ч", 18), ("Статус", 30));
    private readonly FloorPlan _map = new();
    private readonly Label _summary = new()
    {
        Name = "quote", AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly Button _book;
    private List<Space> _items = [];
    private bool _updating;

    internal MapPage(Session session)
    {
        _session = session;
        Name = "mapPage";
        var nextHour = Ui.MoscowNow.Date.AddHours(Ui.MoscowNow.Hour + 1);
        _start.Value = nextHour;
        _end.Value = nextHour.AddHours(1);

        var period = Ui.Row(
            Ui.Label("С"), _start, Ui.Label("до"), _end, Ui.Label("мск"), _free,
            Ui.Button("refreshMap", "Обновить", RefreshPlaces));
        var filters = Ui.Row(Ui.Label("Поиск"), _search, _kind, Ui.Label("От"), _seats, Ui.Label("чел."), _order,
            Ui.Button("resetFilters", "Сбросить", ResetFilters));
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(_map, 0, 0);
        body.Controls.Add(_places, 1, 0);

        _book = Ui.Button("book", "Забронировать", Book, true);
        _book.Enabled = false;
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(_summary, 0, 0);
        footer.Controls.Add(_book, 1, 0);
        Controls.Add(Ui.Stack(2, period, filters, body, footer));

        _start.ValueChanged += (_, _) => RefreshPlaces();
        _end.ValueChanged += (_, _) => RefreshPlaces();
        _search.TextChanged += (_, _) => Filter();
        _free.CheckedChanged += (_, _) => Filter();
        _kind.SelectedIndexChanged += (_, _) => Filter();
        _seats.ValueChanged += (_, _) => Filter();
        _order.SelectedIndexChanged += (_, _) => Filter();
        _places.CurrentCellChanged += (_, _) => UpdateQuote();
        _map.PlaceClicked += SelectSpace;
    }

    private static DateTimePicker TimeInput(string name, string caption) => new()
    {
        Name = name,
        AccessibleName = caption,
        Width = 175,
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "dd.MM.yyyy HH:mm",
        Anchor = AnchorStyles.Left
    };

    private static DateTime Minute(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0);

    internal void RefreshPlaces()
    {
        try
        {
            _items = _session.Spaces(Minute(_start.Value), Minute(_end.Value));
            Filter();
        }
        catch (PracticeException error)
        {
            _items.Clear();
            Filter();
            _summary.Text = error.Message;
        }
    }

    private void ResetFilters()
    {
        _search.Clear();
        _kind.SelectedIndex = _order.SelectedIndex = 0;
        _free.Checked = false;
        _seats.Value = 1;
    }

    private void Filter()
    {
        var previous = _places.CurrentRow?.Tag as Space;
        var search = _search.Text.Trim();
        var source = _items.Where(place =>
            (place.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || place.RateName.Contains(search, StringComparison.OrdinalIgnoreCase))
            && (_kind.SelectedIndex != 1 || place.Kind == "desk")
            && (_kind.SelectedIndex != 2 || place.Kind == "meeting_room")
            && place.Capacity >= _seats.Value
            && (!_free.Checked || place.IsFree));
        var rows = _order.SelectedIndex switch
        {
            1 => source.OrderBy(place => place.HourlyPriceKopecks),
            2 => source.OrderByDescending(place => place.HourlyPriceKopecks),
            3 => source.OrderByDescending(place => place.Capacity),
            _ => source.OrderBy(place => place.Name)
        };
        var places = rows.ToList();
        _updating = true;
        _places.Rows.Clear();
        foreach (var space in places)
            _places.Add(space, space.Name, space.Capacity, space.HourlyPriceKopecks / 100m,
                space.IsFree ? "Свободно" : "Занято");

        _map.ShowPlaces(places);
        if (places.Count > 0)
            _places.CurrentCell = _places.Rows[0].Cells[0];
        if (previous != null)
            SelectSpace(previous.Id);
        _updating = false;
        UpdateQuote();
    }

    private void SelectSpace(long id)
    {
        foreach (DataGridViewRow row in _places.Rows)
        {
            if (row.Tag is Space space && space.Id == id)
            {
                _places.CurrentCell = row.Cells[0];
                if (!_updating)
                    _places.Focus();
                return;
            }
        }
    }

    private void UpdateQuote()
    {
        if (_updating)
            return;
        _book.Enabled = false;
        if (_places.CurrentRow?.Tag is not Space space)
        {
            _summary.Text = "Подходящих мест нет.";
            return;
        }

        _map.SelectPlace(space.Id);
        if (!space.IsFree)
        {
            _summary.Text = $"{space.Name} занято на это время. Выберите другой период или место.";
            return;
        }
        try
        {
            var quote = _session.Preview(space.Id, Minute(_start.Value), Minute(_end.Value));
            var discount = quote.DiscountPercent > 0 ? $"   Скидка {quote.DiscountPercent} %" : "";
            _summary.Text = $"{space.Name}   {space.RateName}   {quote.Minutes} мин.{discount}   Итого {Ui.Price(quote.TotalKopecks)}";
            _book.Enabled = true;
        }
        catch (PracticeException error)
        {
            _summary.Text = error.Message;
        }
    }

    private void Book()
    {
        var space = _places.Selected<Space>();
        UpdateQuote();
        if (!_book.Enabled)
            throw new PracticeException(_summary.Text);
        var interval = $"{_start.Value:dd.MM.yyyy HH:mm} – {_end.Value:dd.MM.yyyy HH:mm} мск";
        if (MessageBox.Show(this, $"{interval}\n{_summary.Text}\n\nПодтвердить бронирование?", "СпейсВорк",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            var booking = _session.Book(space.Id, Minute(_start.Value), Minute(_end.Value));
            using var pass = new PassForm(booking);
            pass.ShowDialog(this);
        }
        finally
        {
            RefreshPlaces();
        }
    }
}
