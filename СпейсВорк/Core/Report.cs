using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace SpaceWork.Core;

internal static class Report
{
    private static readonly XNamespace Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relations = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    // Текстовые ячейки хранятся как строки, в том числе имена, начинающиеся со знака "=".
    private static XElement Cell(string text) => new(Sheet + "c", new XAttribute("t", "inlineStr"),
        new XElement(Sheet + "is", new XElement(Sheet + "t", text)));

    private static XElement Number(decimal value) => new(Sheet + "c", new XElement(Sheet + "v", value));

    private static XElement Link(string type, string target) =>
        new(Relations + "Relationships", new XElement(Relations + "Relationship",
            new XAttribute("Id", "rId1"), new XAttribute("Type", Office.NamespaceName + "/" + type),
            new XAttribute("Target", target)));

    internal static byte[] Create(List<Booking> bookings)
    {
        var rows = new XElement(Sheet + "sheetData",
            new XElement(Sheet + "row", Cell("№"), Cell("Клиент"), Cell("Место"), Cell("Начало (МСК)"),
                Cell("Конец (МСК)"), Cell("Статус"), Cell("Скидка, %"), Cell("Сумма, ₽")));
        foreach (var b in bookings)
        {
            rows.Add(new XElement(Sheet + "row", Number(b.Id), Cell(b.ClientName), Cell(b.SpaceName),
                Cell(b.Start.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)),
                Cell(b.End.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)),
                Cell(b.Status == "confirmed" ? "Подтверждена" : "Отменена"),
                Number(b.DiscountPercent), Number(b.TotalKopecks / 100m)));
        }
        int[] widths = [9, 30, 26, 22, 22, 20, 15, 16];
        var columns = new XElement(Sheet + "cols", widths.Select((width, i) =>
            new XElement(Sheet + "col", new XAttribute("min", i + 1), new XAttribute("max", i + 1),
                new XAttribute("width", width), new XAttribute("customWidth", 1))));
        var sheet = new XElement(Sheet + "worksheet",
            new XElement(Sheet + "sheetPr", new XElement(Sheet + "pageSetUpPr", new XAttribute("fitToPage", 1))),
            columns, rows, new XElement(Sheet + "autoFilter", new XAttribute("ref", $"A1:H{bookings.Count + 1}")),
            new XElement(Sheet + "pageSetup", new XAttribute("orientation", "landscape"),
                new XAttribute("fitToWidth", 1), new XAttribute("fitToHeight", 0)));
        var workbook = new XElement(Sheet + "workbook", new XAttribute(XNamespace.Xmlns + "r", Office),
            new XElement(Sheet + "sheets", new XElement(Sheet + "sheet", new XAttribute("name", "Бронирования"),
                new XAttribute("sheetId", 1), new XAttribute(Office + "id", "rId1"))));
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Add(string name, XElement xml)
            {
                using var output = zip.CreateEntry(name).Open();
                xml.Save(output);
            }
            Add("[Content_Types].xml", XElement.Parse("""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """));
            Add("_rels/.rels", Link("officeDocument", "xl/workbook.xml"));
            Add("xl/workbook.xml", workbook);
            Add("xl/_rels/workbook.xml.rels", Link("worksheet", "worksheets/sheet1.xml"));
            Add("xl/worksheets/sheet1.xml", sheet);
        }
        return buffer.ToArray();
    }
}
