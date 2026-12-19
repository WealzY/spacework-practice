using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal sealed class MembershipPage : UserControl
{
    private readonly Session _session;
    private readonly Label _hint = Ui.Label("");
    private readonly DataGridView _table;

    internal MembershipPage(Session session)
    {
        Name = "membershipPage";
        _session = session;
        if (session.User.IsAdmin)
        {
            _table = Ui.Table("plans", "Виды абонементов", ("Вид абонемента", 50), ("Срок, дней", 25), ("Скидка", 25));
            _hint.Text = "Чтобы выдать абонемент, выберите его в таблице.";
            Controls.Add(Ui.Stack(1, _hint, _table, Ui.Row(
                Ui.Button("addPlan", "Добавить", () => Edit(null)),
                Ui.Button("editPlan", "Изменить", () => Edit(_table.Selected<Plan>())),
                Ui.Button("issue", "Выдать клиенту", Issue, true))));
        }
        else
        {
            _table = Ui.Table("memberships", "Мои абонементы", ("Абонемент", 32), ("С", 18),
                ("По", 18), ("Скидка", 13), ("Состояние", 19));
            Controls.Add(Ui.Stack(1, _hint, _table, Ui.Row(Ui.Button("reloadPlans", "Обновить", Reload))));
        }
    }

    internal void Reload()
    {
        _table.Rows.Clear();
        if (_session.User.IsAdmin)
        {
            foreach (var plan in _session.Plans())
                _table.Add(plan, plan.Name, plan.DurationDays, plan.DiscountPercent + " %");
            return;
        }

        var today = DateOnly.FromDateTime(Ui.MoscowNow);
        foreach (var item in _session.Memberships())
        {
            string status = today < item.StartsOn ? "Ожидается" : today > item.EndsOn ? "Завершён" : "Действует";
            _table.Add(item, item.PlanName, item.StartsOn.ToString("dd.MM.yyyy"), item.EndsOn.ToString("dd.MM.yyyy"),
                item.DiscountPercent + " %", status);
        }
        _hint.Text = _table.Rows.Count > 0
            ? "Скидка учитывается при бронировании автоматически."
            : "У вас пока нет абонементов. Для оформления обратитесь к администратору.";
    }

    private void Edit(Plan? plan)
    {
        var name = EditorDialog.TitleField(plan?.Name);
        var days = EditorDialog.Number("days", plan?.DurationDays ?? 30, 1, 3650);
        var discount = EditorDialog.Number("discount", plan?.DiscountPercent ?? 10, 0, 100);
        using var dialog = new EditorDialog(plan == null ? "Новый вид абонемента" : "Изменить вид абонемента",
            () => _session.SavePlan(new Plan(plan?.Id ?? 0, name.Text, (int)days.Value, (int)discount.Value)),
            ("Название", name), ("Срок, дней", days), ("Скидка, %", discount));
        if (dialog.ShowDialog(this) == DialogResult.OK)
            Reload();
    }

    private void Issue()
    {
        var plan = _table.Selected<Plan>();
        var clients = _session.Clients();
        if (clients.Count == 0)
            throw new PracticeException("Сначала зарегистрируйте клиента.");
        var client = Ui.Combo("client", "Клиент", 295,
            clients.Select(user => $"{user.Name} ({user.Email})").ToArray());
        client.DropDownWidth = 500;
        var start = new DateTimePicker { Name = "startsOn", Value = Ui.MoscowNow.Date, Format = DateTimePickerFormat.Short };
        var chosen = new TextBox { Name = "plan", ReadOnly = true, Text = plan.Name };
        using var dialog = new EditorDialog("Выдать абонемент",
            () => _session.Issue(clients[client.SelectedIndex].Id, plan.Id, DateOnly.FromDateTime(start.Value)),
            ("Клиент", client), ("Абонемент", chosen), ("Начало действия", start));
        if (dialog.ShowDialog(this) == DialogResult.OK)
            MessageBox.Show(this, "Абонемент выдан.", "СпейсВорк", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
