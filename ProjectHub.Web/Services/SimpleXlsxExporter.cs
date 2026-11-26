using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace ProjectHub.Web.Services;

public static class SimpleXlsxExporter
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static byte[] Create(params (string Name, IReadOnlyList<IReadOnlyList<string>> Rows)[] sheets)
    {
        if (sheets.Length == 0) throw new ArgumentException("At least one worksheet is required.", nameof(sheets));
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            var contentTypes = new XElement("{http://schemas.openxmlformats.org/package/2006/content-types}Types",
                new XElement("{http://schemas.openxmlformats.org/package/2006/content-types}Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement("{http://schemas.openxmlformats.org/package/2006/content-types}Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement("{http://schemas.openxmlformats.org/package/2006/content-types}Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")));
            for (var i = 0; i < sheets.Length; i++) contentTypes.Add(new XElement("{http://schemas.openxmlformats.org/package/2006/content-types}Override", new XAttribute("PartName", $"/xl/worksheets/sheet{i + 1}.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
            WriteXml(archive, "[Content_Types].xml", new XDocument(contentTypes));
            WriteXml(archive, "_rels/.rels", new XDocument(new XElement(PackageRelationships + "Relationships",
                new XElement(PackageRelationships + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), new XAttribute("Target", "xl/workbook.xml")))));

            var workbook = new XElement(Main + "workbook", new XAttribute(XNamespace.Xmlns + "r", OfficeRelationships),
                new XElement(Main + "sheets", sheets.Select((sheet, i) => new XElement(Main + "sheet", new XAttribute("name", CleanSheetName(sheet.Name)), new XAttribute("sheetId", i + 1), new XAttribute(OfficeRelationships + "id", $"rId{i + 1}")))));
            WriteXml(archive, "xl/workbook.xml", new XDocument(workbook));
            WriteXml(archive, "xl/_rels/workbook.xml.rels", new XDocument(new XElement(PackageRelationships + "Relationships",
                sheets.Select((_, i) => new XElement(PackageRelationships + "Relationship", new XAttribute("Id", $"rId{i + 1}"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"), new XAttribute("Target", $"worksheets/sheet{i + 1}.xml"))))));

            for (var i = 0; i < sheets.Length; i++)
            {
                var rows = sheets[i].Rows.Select((row, rowIndex) => new XElement(Main + "row", new XAttribute("r", rowIndex + 1),
                    row.Select((value, columnIndex) => new XElement(Main + "c", new XAttribute("r", $"{ColumnName(columnIndex)}{rowIndex + 1}"), new XAttribute("t", "inlineStr"),
                        new XElement(Main + "is", new XElement(Main + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value ?? ""))))));
                WriteXml(archive, $"xl/worksheets/sheet{i + 1}.xml", new XDocument(new XElement(Main + "worksheet", new XElement(Main + "sheetData", rows))));
            }
        }
        return output.ToArray();
    }

    private static string CleanSheetName(string value)
    {
        var name = new string(value.Where(x => x is not ('[' or ']' or ':' or '*' or '?' or '/' or '\\')).Take(31).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(name) ? "Data" : name;
    }

    private static string ColumnName(int index)
    {
        var result = new StringBuilder();
        for (var value = index + 1; value > 0; value = (value - 1) / 26) result.Insert(0, (char)('A' + (value - 1) % 26));
        return result.ToString();
    }

    private static void WriteXml(ZipArchive archive, string path, XDocument document)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        document.Save(writer, SaveOptions.DisableFormatting);
    }
}
