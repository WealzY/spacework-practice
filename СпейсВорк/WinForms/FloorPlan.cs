using SpaceWork.Core;

namespace SpaceWork.WinForms;

/// <summary>План с кнопками мест. Координаты в каталоге задаются в процентах.</summary>
internal sealed class FloorPlan : UserControl
{
    private static readonly Color Available = Color.FromArgb(217, 240, 224);
    private static readonly Color Busy = Color.FromArgb(250, 220, 218);
    private readonly Panel _floor = new()
    {
        Name = "floor", Dock = DockStyle.Fill, BackColor = Ui.Paper, BorderStyle = BorderStyle.FixedSingle
    };
    private readonly ToolTip _tip = new();

    internal event Action<long>? PlaceClicked;

    internal FloorPlan()
    {
        Name = "officeMap";
        AccessibleName = "Карта офиса";
        Dock = DockStyle.Fill;
        var free = Ui.Label(" Свободно ");
        free.BackColor = Available;
        var busy = Ui.Label(" Занято ");
        busy.BackColor = Busy;
        var selected = Ui.Label(" Выбрано ");
        selected.BackColor = Ui.Accent;
        selected.ForeColor = Color.White;
        Controls.Add(Ui.Stack(0, _floor, Ui.Row(free, busy, selected)));
        _floor.Resize += (_, _) => ArrangePlaces();
    }

    internal void ShowPlaces(List<Space> places)
    {
        _tip.RemoveAll();
        _floor.SuspendLayout();
        while (_floor.Controls.Count > 0)
            _floor.Controls[0].Dispose();

        foreach (var space in places)
        {
            var button = new Button
            {
                Text = space.Name,
                Tag = space,
                AccessibleName = space.Name,
                Name = $"space{space.Id}",
                BackColor = space.IsFree ? Available : Busy,
                ForeColor = Ui.Ink,
                FlatStyle = FlatStyle.Flat,
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };
            var status = space.IsFree ? "Свободно" : "Занято";
            button.AccessibleDescription = status;
            button.FlatAppearance.BorderColor = Color.SlateGray;
            button.Click += (_, _) => PlaceClicked?.Invoke(space.Id);
            _tip.SetToolTip(button, $"{space.Name}. {status}. Вместимость {space.Capacity} чел. {Ui.Price(space.HourlyPriceKopecks)}/ч");
            _floor.Controls.Add(button);
        }
        _floor.ResumeLayout();
        ArrangePlaces();
    }

    internal void SelectPlace(long id)
    {
        foreach (Button button in _floor.Controls)
        {
            var space = (Space)button.Tag!;
            var selected = space.Id == id;
            button.BackColor = selected ? Ui.Accent : space.IsFree ? Available : Busy;
            button.ForeColor = selected ? Color.White : Ui.Ink;
        }
    }

    private void ArrangePlaces()
    {
        var size = _floor.ClientSize;
        if (size.Width < 100 || size.Height < 70)
            return;
        foreach (Button button in _floor.Controls)
        {
            var space = (Space)button.Tag!;
            var room = space.Kind == "meeting_room";
            var width = (int)(size.Width * (room ? 0.32 : 0.145));
            var height = Math.Min(3 * Font.Height + 4, size.Height / 4);
            var x = (int)Math.Round(space.MapX * size.Width / 100) - width / 2;
            var y = (int)Math.Round(space.MapY * size.Height / 100) - height / 2;
            button.SetBounds(Math.Clamp(x, 2, size.Width - width - 2),
                Math.Clamp(y, 2, size.Height - height - 2), width, height);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _tip.Dispose();
        base.Dispose(disposing);
    }
}
