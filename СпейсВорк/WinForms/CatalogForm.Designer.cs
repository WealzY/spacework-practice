namespace SpaceWork.WinForms;

partial class CatalogForm
{
    private TabControl _tabs = null!;
    private Label _account = null!;
    private Button _logout = null!;

    private void InitializeComponent()
    {
        _tabs = new TabControl();
        _account = new Label();
        _logout = new Button();
        var header = new Panel();
        var logo = new Label();
        var brand = new Label();
        SuspendLayout();

        header.Dock = DockStyle.Top;
        header.Name = "header";
        header.Height = 54;
        header.Padding = new Padding(3, 5, 6, 8);
        logo.Dock = DockStyle.Left;
        logo.Width = 46;
        logo.Name = "logo";
        logo.BackColor = Color.FromArgb(25, 96, 109);
        logo.ForeColor = Color.White;
        logo.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        logo.Text = "СВ";
        logo.TextAlign = ContentAlignment.MiddleCenter;
        brand.Name = "brand";
        brand.Dock = DockStyle.Left;
        brand.Width = 147;
        brand.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        brand.Text = "СпейсВорк";
        brand.TextAlign = ContentAlignment.MiddleCenter;
        _account.Name = "account";
        _account.Dock = DockStyle.Fill;
        _account.TextAlign = ContentAlignment.MiddleRight;
        _account.AutoEllipsis = true;
        _account.Padding = new Padding(0, 0, 15, 0);
        _logout.Name = "logout";
        _logout.Dock = DockStyle.Right;
        _logout.Text = "Выйти";
        _logout.FlatStyle = FlatStyle.Flat;
        _logout.BackColor = Color.White;
        _logout.FlatAppearance.BorderColor = Color.Silver;
        _logout.Width = 90;
        _logout.Click += LogoutClick;
        header.Controls.Add(_account);
        header.Controls.Add(_logout);
        header.Controls.Add(brand);
        header.Controls.Add(logo);

        _tabs.Name = "sections";
        _tabs.Dock = DockStyle.Fill;
        _tabs.Padding = new Point(15, 5);
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10);
        Text = "СпейсВорк — бронирование мест";
        Name = "main";
        ClientSize = new Size(1080, 635);
        MinimumSize = new Size(925, 545);
        Padding = new Padding(10, 4, 10, 10);
        StartPosition = FormStartPosition.CenterScreen;
        ForeColor = Color.FromArgb(27, 47, 53);
        BackColor = Color.FromArgb(242, 246, 247);
        Controls.Add(_tabs);
        Controls.Add(header);
        ResumeLayout(false);
    }
}
