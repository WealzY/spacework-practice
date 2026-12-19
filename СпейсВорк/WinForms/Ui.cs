using Microsoft.Data.Sqlite;
using SpaceWork.Core;

namespace SpaceWork.WinForms;

internal static class Ui
{
    internal static readonly Color Accent = Color.FromArgb(25, 96, 109);
    internal static readonly Color Paper = Color.FromArgb(242, 246, 247);
    internal static readonly Color Ink = Color.FromArgb(27, 47, 53);

    internal static DateTime MoscowNow => DateTime.SpecifyKind(DateTime.UtcNow.AddHours(3), DateTimeKind.Unspecified);

    internal static string Price(long kopecks) => $"{kopecks / 100m:N2} ₽";

    internal static Label Label(string text, bool bold = false) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        ForeColor = Ink,
        Font = new Font("Segoe UI", 10, bold ? FontStyle.Bold : FontStyle.Regular),
        Margin = new Padding(3, 5, 6, 5)
    };

    internal static Button Button(string name, string text, Action onClick, bool primary = false)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(80, 32),
            Padding = new Padding(8, 3, 8, 3),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Ink,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Color.Silver;
        button.Click += (_, _) => Run(onClick);
        return button;
    }

    internal static void Run(Action operation)
    {
        try
        {
            operation();
        }
        catch (PracticeException error)
        {
            MessageBox.Show(error.Message, "СпейсВорк", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (SqliteException)
        {
            MessageBox.Show("Не удалось обратиться к базе. Проверьте доступ к файлу SQLite и повторите действие.",
                "СпейсВорк", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(error.Message, "Проверьте доступ к файлу", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    internal static ComboBox Combo(string name, string caption, int width, params string[] choices)
    {
        var list = new ComboBox
        {
            Name = name,
            AccessibleName = caption,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Anchor = AnchorStyles.Left
        };
        list.Items.AddRange(choices);
        if (list.Items.Count > 0)
            list.SelectedIndex = 0;
        return list;
    }

    internal static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty,
            WrapContents = false
        };
        row.Controls.AddRange(controls);
        return row;
    }

    internal static TableLayoutPanel Stack(int stretch, params Control[] children)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = children.Length
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < children.Length; index++)
        {
            stack.RowStyles.Add(index == stretch
                ? new RowStyle(SizeType.Percent, 100)
                : new RowStyle(SizeType.AutoSize));
            stack.Controls.Add(children[index], 0, index);
        }
        return stack;
    }

    internal static DataGridView Table(string name, string title, params (string Caption, int Weight)[] headers)
    {
        var table = new DataGridView
        {
            Name = name,
            AccessibleName = title,
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = Color.Gainsboro,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false
        };
        table.DefaultCellStyle.Padding = new Padding(3, 5, 3, 5);
        table.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        table.DefaultCellStyle.SelectionBackColor = Accent;
        table.DefaultCellStyle.SelectionForeColor = Color.White;
        table.AlternatingRowsDefaultCellStyle.BackColor = Paper;
        foreach (var header in headers)
        {
            table.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = header.Caption,
                FillWeight = header.Weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }
        return table;
    }

    internal static void Add(this DataGridView grid, object item, params object[] values)
    {
        var index = grid.Rows.Add(values);
        grid.Rows[index].Tag = item;
    }

    internal static T Selected<T>(this DataGridView grid) where T : class =>
        grid.CurrentRow?.Tag as T ?? throw new PracticeException("Выберите строку в таблице.");
}
