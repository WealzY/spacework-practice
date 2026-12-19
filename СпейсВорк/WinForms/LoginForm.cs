using SpaceWork.Core;

namespace SpaceWork.WinForms;

/// <summary>Авторизация и создание учётной записи клиента или первого администратора.</summary>
internal sealed class LoginForm : Form
{
    private readonly Workspace _database;
    private readonly TextBox _name = new() { Name = "userName", AccessibleName = "Имя", MaxLength = 100 };
    private readonly TextBox _email = new() { Name = "email", AccessibleName = "Электронная почта" };
    private readonly TextBox _password = new() { Name = "password", AccessibleName = "Пароль", UseSystemPasswordChar = true };
    private readonly Label _title = Ui.Label("", true);
    private readonly Label _hint = Ui.Label("");
    private readonly Label _nameLabel = Ui.Label("Имя");
    private readonly Button _submit;
    private readonly Button _switch;
    private bool _register;
    private bool _first;

    internal Session Session { get; private set; } = null!;

    internal LoginForm(Workspace database)
    {
        _database = database;
        Name = "login";
        Text = "СпейсВорк — вход";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;
        Padding = new Padding(20, 15, 20, 15);
        _submit = Ui.Button("submit", "Войти", Submit, true);
        _switch = Ui.Button("changeMode", "Регистрация", () => ShowMode(!_register));
        _title.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        _hint.MaximumSize = new Size(345, 0);
        var fields = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 355));
        foreach (var input in new[] { _name, _email, _password })
            input.Dock = DockStyle.Top;

        fields.Controls.AddRange([
            _title, _hint, _nameLabel, _name,
            Ui.Label("Электронная почта"), _email, Ui.Label("Пароль"), _password,
            Ui.Row(_submit, _switch)
        ]);
        fields.Location = new Point(Padding.Left, Padding.Top);
        Controls.Add(fields);
        AcceptButton = _submit;
        ShowMode(false);
    }

    private void ShowMode(bool register)
    {
        _first = _database.NeedsAdmin;
        _register = _first || register;
        _title.Text = _register ? "Создание учётной записи" : "Вход в СпейсВорк";
        _hint.Text = _first
            ? "Первый пользователь станет администратором. Задайте пароль от 8 символов."
            : "Вы создаёте аккаунт клиента. Пароль от 8 символов.";
        _hint.Visible = _register;
        _name.Visible = _nameLabel.Visible = _register;
        _submit.Text = _register ? "Создать аккаунт" : "Войти";
        _switch.Visible = !_first;
        _switch.Text = _register ? "Вернуться ко входу" : "Регистрация";
        _password.Clear();
        ActiveControl = _register ? _name : _email;
    }

    private void Submit()
    {
        var email = _email.Text.Trim();
        if (_register)
        {
            if (_first != _database.NeedsAdmin)
            {
                ShowMode(false);
                throw new PracticeException("Администратор уже создан. Войдите или зарегистрируйте клиента.");
            }
            _database.Register(_name.Text.Trim(), email, _password.Text, _first);
            _register = false;
        }
        Session = _database.Login(email, _password.Text);
        DialogResult = DialogResult.OK;
    }
}
