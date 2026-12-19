using SpaceWork.Core;

namespace SpaceWork.WinForms;

/// <summary>Окно клиента или администратора с доступными ему разделами.</summary>
public sealed partial class CatalogForm : Form
{
    internal bool SignOut { get; private set; }

    public CatalogForm()
    {
        InitializeComponent();
    }

    internal CatalogForm(Session session) : this()
    {
        var user = session.User;
        var role = user.IsAdmin ? "Администратор" : "Клиент";
        _account.Text = $"{user.Name}  ({role})";

        var catalog = new MapPage(session);
        AddTab("Карта офиса", catalog, catalog.RefreshPlaces);
        var bookings = new BookingsPage(session);
        AddTab(user.IsAdmin ? "Все бронирования" : "Мои бронирования", bookings, bookings.Reload);

        var memberships = new MembershipPage(session);
        AddTab("Абонементы", memberships, memberships.Reload);
        if (user.IsAdmin)
        {
            var editor = new CatalogEditor(session);
            AddTab("Места и тарифы", editor, editor.Reload);
        }
        Shown += (_, _) => Ui.Run(catalog.RefreshPlaces);
    }

    private void AddTab(string title, Control content, Action reload)
    {
        var page = new TabPage(title) { BackColor = Color.White, Padding = new Padding(9) };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);
        _tabs.TabPages.Add(page);
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            if (_tabs.SelectedTab == page)
                Ui.Run(reload);
        };
    }

    private void LogoutClick(object? sender, EventArgs e)
    {
        SignOut = true;
        Close();
    }
}
