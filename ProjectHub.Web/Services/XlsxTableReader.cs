using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace ProjectHub.Web.Services;

public sealed record XlsxTable(IReadOnlyDictionary<string, int> Headers, IReadOnlyList<IReadOnlyDictionary<int, string>> Rows)
{
    public int FindHeader(params string[] names) => names
        .Select(name => Normalize(name))
        .Select(name => Headers.GetValueOrDefault(name, -1))
        .FirstOrDefault(index => index >= 0, -1);

    public static string Normalize(string value) => new(value.Normalize(NormalizationForm.FormD)
        .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
        .Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

public static class XlsxTableReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static XlsxTable Read(Stream input)
    {
        using var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > 256 || archive.Entries.Sum(entry => entry.Length) > 25L * 1024 * 1024)
            throw new InvalidDataException("File Excel vượt giới hạn dung lượng dữ liệu bên trong.");
        var workbook = LoadXml(archive, "xl/workbook.xml");
        var relationId = workbook.Root?.Element(Main + "sheets")?.Elements(Main + "sheet")
            .FirstOrDefault()?.Attribute(Relationships + "id")?.Value
            ?? throw new InvalidDataException("Không tìm thấy worksheet trong file Excel.");
        var rels = LoadXml(archive, "xl/_rels/workbook.xml.rels");
        var target = rels.Root?.Elements(PackageRelationships + "Relationship")
            .FirstOrDefault(item => item.Attribute("Id")?.Value == relationId)?.Attribute("Target")?.Value
            ?? throw new InvalidDataException("Không đọc được worksheet đầu tiên.");
        var sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target.TrimStart('/');
        sheetPath = sheetPath.Replace("xl/../", "", StringComparison.Ordinal);
        var sheet = LoadXml(archive, sheetPath);
        var sharedStrings = ReadSharedStrings(archive);
        var rows = sheet.Descendants(Main + "row").Select(row =>
        {
            var cells = new Dictionary<int, string>();
            foreach (var cell in row.Elements(Main + "c"))
            {
                var column = ColumnIndex(cell.Attribute("r")?.Value ?? "");
                if (column < 0 || column >= 32)
                    throw new InvalidDataException("File Excel có quá nhiều cột được hỗ trợ.");
                var value = cell.Attribute("t")?.Value switch
                {
                    "inlineStr" => string.Concat(cell.Descendants(Main + "t").Select(text => text.Value)),
                    "s" => SharedString(sharedStrings, cell.Element(Main + "v")?.Value),
                    _ => cell.Element(Main + "v")?.Value ?? ""
                };
                cells[column] = value.Trim();
            }
            return cells;
        }).Where(row => row.Count > 0).ToList();

        if (rows.Count is 0 or > 10_001)
            throw new InvalidDataException("File Excel chưa có dữ liệu hoặc vượt giới hạn 10.000 dòng.");
        var headers = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var cell in rows[0])
        {
            var key = XlsxTable.Normalize(cell.Value);
            if (key.Length == 0 || !headers.TryAdd(key, cell.Key))
                throw new InvalidDataException("Tên cột trong file Excel bị trống hoặc trùng lặp.");
        }
        return new XlsxTable(headers, rows.Skip(1).Select(row => (IReadOnlyDictionary<int, string>)row).ToList());
    }

    private static XDocument LoadXml(ZipArchive archive, string path)
    {
        var entry = archive.GetEntry(path) ?? throw new InvalidDataException("File không đúng định dạng .xlsx hoặc thiếu worksheet.");
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return [];
        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        return document.Root?.Elements(Main + "si")
            .Select(item => string.Concat(item.Descendants(Main + "t").Select(text => text.Value))).ToList() ?? [];
    }

    private static string SharedString(IReadOnlyList<string> strings, string? index) =>
        int.TryParse(index, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
        && value >= 0 && value < strings.Count ? strings[value] : "";

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        var found = false;
        foreach (var character in reference)
        {
            if (!char.IsLetter(character)) break;
            found = true;
            index = index * 26 + (char.ToUpperInvariant(character) - 'A' + 1);
        }
        return found ? index - 1 : -1;
    }
}
