using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal sealed class BookingsPage : UserControl
{
    private readonly Session _session;
    private readonly DataGridView _bookings = Ui.Table("bookings", "Бронирования",
        ("№", 6), ("Клиент", 13), ("Место", 15), ("Начало, мск", 18), ("Конец, мск", 18),
        ("Скидка", 9), ("Итого", 11), ("Статус", 13));
    private readonly Button _pass;
    private readonly Button _cancel;
    private readonly Label _counter = Ui.Label("");

    internal BookingsPage(Session session)
    {
        Name = "bookingsPage";
        _session = session;
        _bookings.Columns[1].Visible = session.User.IsAdmin;
        _pass = Ui.Button("showPass", "QR-пропуск", ShowPass, true);
        _cancel = Ui.Button("cancelBooking", "Отменить бронь", Cancel);
        var toolbar = Ui.Row(_pass, _cancel, Ui.Button("reloadBookings", "Обновить", Reload));
        if (session.User.IsAdmin)
            toolbar.Controls.Add(Ui.Button("report", "Отчёт Excel", SaveReport));
        Controls.Add(Ui.Stack(1, toolbar, _bookings, _counter));
        _bookings.CurrentCellChanged += (_, _) => UpdateButtons();
    }

    internal void Reload()
    {
        var rows = _session.Bookings();
        _bookings.Rows.Clear();
        foreach (var booking in rows)
        {
            _bookings.Add(booking, booking.Id, booking.ClientName, booking.SpaceName,
                booking.Start.ToString("dd.MM.yyyy HH:mm"), booking.End.ToString("dd.MM.yyyy HH:mm"),
                booking.DiscountPercent + " %", Ui.Price(booking.TotalKopecks),
                booking.Status == "cancelled" ? "Отменено" : "Подтверждено");
        }
        _counter.Text = $"Бронирований: {rows.Count}";
        if (rows.Count > 0)
            _bookings.CurrentCell = _bookings.Rows[0].Cells[0];
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var booking = _bookings.CurrentRow?.Tag as Booking;
        _pass.Enabled = booking is { Status: "confirmed", PassCode: not null };
        _cancel.Enabled = booking is { Status: "confirmed" } && booking.End > Ui.MoscowNow;
    }

    private void ShowPass()
    {
        var id = _bookings.Selected<Booking>().Id;
        var booking = _session.Bookings().FirstOrDefault(item => item.Id == id);
        if (booking is not { Status: "confirmed", PassCode: not null })
        {
            Reload();
            throw new PracticeException("Пропуск больше не действует.");
        }
        using var pass = new PassForm(booking);
        pass.ShowDialog(this);
    }

    private void Cancel()
    {
        var booking = _bookings.Selected<Booking>();
        if (MessageBox.Show(this, $"Отменить бронь № {booking.Id} на {booking.Start:dd.MM.yyyy HH:mm}?",
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            _session.Cancel(booking.Id);
            Reload();
        }
    }

    private void SaveReport()
    {
        using var dialog = new SaveFileDialog
        {
            FileName = $"Бронирования {Ui.MoscowNow:yyyy-MM-dd}.xlsx",
            Filter = "Книга Excel (*.xlsx)|*.xlsx"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllBytes(dialog.FileName, _session.ExportReport());
            _counter.Text = $"Отчёт сохранён. {dialog.FileName}";
        }
    }
}
