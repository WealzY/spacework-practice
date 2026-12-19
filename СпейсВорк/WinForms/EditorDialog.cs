namespace SpaceWork.WinForms;

/// <summary>Общая форма ввода для небольших справочников администратора.</summary>
internal sealed class EditorDialog : Form
{
    internal EditorDialog(string title, Action save, params (string Caption, Control Input)[] fields)
    {
        Name = "editor";
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10);
        BackColor = Ui.Paper;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = false;
        Padding = new Padding(15);

        var body = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        foreach (var (caption, input) in fields)
        {
            input.AccessibleName = caption;
            input.Anchor = AnchorStyles.Left;
            input.Margin = new Padding(5, 6, 3, 6);
            input.Width = 295;
            body.Controls.Add(Ui.Label(caption));
            body.Controls.Add(input);
        }
        var accept = Ui.Button("save", "Сохранить", () =>
        {
            save();
            DialogResult = DialogResult.OK;
        }, true);
        var cancel = Ui.Button("cancel", "Отмена", () => DialogResult = DialogResult.Cancel);
        var buttons = Ui.Row(accept, cancel);
        buttons.Padding = new Padding(0, 7, 0, 0);
        body.Controls.Add(buttons);
        body.SetColumnSpan(buttons, 2);
        Controls.Add(body);
        AcceptButton = accept;
        CancelButton = cancel;
    }

    internal static TextBox TitleField(string? title) => new()
    {
        Name = "title", Text = title ?? "", MaxLength = 100
    };

    internal static NumericUpDown Number(string name, decimal value, decimal min, decimal max, int decimals = 0)
        => new()
        {
            Name = name, Minimum = min, Maximum = max, DecimalPlaces = decimals, Value = value
        };
}
