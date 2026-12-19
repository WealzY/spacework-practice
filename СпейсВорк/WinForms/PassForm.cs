using System.Drawing.Imaging;
using QRCoder;
using SpaceWork.Core;

namespace SpaceWork.WinForms;

/// <summary>Пропуск по подтверждённому бронированию.</summary>
internal sealed class PassForm : Form
{
    private readonly Bitmap _image;
    private readonly Booking _booking;

    internal PassForm(Booking booking)
    {
        _booking = booking;
        Text = "СпейсВорк — QR-пропуск";
        Name = "pass";
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(18);
        MinimumSize = new Size(350, 0);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        using var data = QRCodeGenerator.GenerateQrCode(booking.PassCode!, QRCodeGenerator.ECCLevel.M);
        using var qr = new QRCode(data);
        _image = qr.GetGraphic(6);
        var picture = new PictureBox
        {
            Name = "qr", AccessibleName = "QR-код пропуска", Image = _image,
            SizeMode = PictureBoxSizeMode.AutoSize, Anchor = AnchorStyles.None
        };
        var body = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1
        };
        var done = Ui.Button("closePass", "Закрыть", Close);
        body.Controls.AddRange([
            Ui.Label($"Бронь № {booking.Id}   {booking.SpaceName}", true),
            Ui.Label(booking.ClientName),
            Ui.Label($"{booking.Start:dd.MM.yyyy HH:mm} – {booking.End:dd.MM.yyyy HH:mm} мск"),
            Ui.Label($"Стоимость {Ui.Price(booking.TotalKopecks)}   Скидка {booking.DiscountPercent} %"),
            picture,
            Ui.Row(Ui.Button("savePass", "Сохранить PNG", SaveImage, true), done)
        ]);
        body.Location = new Point(Padding.Left, Padding.Top);
        Controls.Add(body);
        CancelButton = done;
    }

    private void SaveImage()
    {
        using var dialog = new SaveFileDialog
        {
            FileName = $"Пропуск {_booking.Id}.png", Filter = "Изображение PNG (*.png)|*.png"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _image.Save(dialog.FileName, ImageFormat.Png);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _image.Dispose();
        base.Dispose(disposing);
    }
}
