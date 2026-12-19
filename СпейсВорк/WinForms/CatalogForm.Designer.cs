namespace SpaceWork.WinForms;

partial class CatalogForm
{
    private DataGridView _places = null!;
    private Label _status = null!;

    private void InitializeComponent()
    {
        _places = new DataGridView();
        _status = new Label();
        var place = new DataGridViewTextBoxColumn();
        var kind = new DataGridViewTextBoxColumn();
        var capacity = new DataGridViewTextBoxColumn();
        var rate = new DataGridViewTextBoxColumn();
        var price = new DataGridViewTextBoxColumn();
        ((System.ComponentModel.ISupportInitialize)_places).BeginInit();
        SuspendLayout();

        _places.Name = "places";
        _places.Dock = DockStyle.Fill;
        _places.AccessibleName = "Каталог мест";
        _places.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _places.AllowUserToAddRows = false;
        _places.AllowUserToDeleteRows = false;
        _places.ReadOnly = true;
        _places.RowHeadersVisible = false;
        _places.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _places.BackgroundColor = SystemColors.Window;
        _places.Columns.AddRange(place, kind, capacity, rate, price);

        place.Name = "Place";
        place.HeaderText = "Место";
        kind.Name = "Kind";
        kind.HeaderText = "Тип";
        capacity.Name = "Capacity";
        capacity.HeaderText = "Вместимость";
        capacity.ValueType = typeof(int);
        rate.Name = "Rate";
        rate.HeaderText = "Тариф";
        price.Name = "Price";
        price.HeaderText = "Цена, ₽/ч";
        price.ValueType = typeof(decimal);
        price.DefaultCellStyle.Format = "0.##";
        price.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        _status.Name = "status";
        _status.Dock = DockStyle.Bottom;
        _status.Height = 30;
        _status.Padding = new Padding(6, 0, 0, 0);
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Text = "Загрузка каталога…";

        AutoScaleMode = AutoScaleMode.Font;
        Text = "СпейсВорк — каталог мест";
        ClientSize = new Size(860, 430);
        MinimumSize = new Size(660, 300);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(8);
        Controls.Add(_places);
        Controls.Add(_status);
        ((System.ComponentModel.ISupportInitialize)_places).EndInit();
        ResumeLayout(false);
    }
}
