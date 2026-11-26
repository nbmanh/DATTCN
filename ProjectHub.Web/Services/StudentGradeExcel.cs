using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace ProjectHub.Web.Services;

public sealed record StudentGradeImportRow(int RowNumber, string StudentCode, string FullName, string? ScoreText, string Note, string Email = "", string StaffCode = "", string Department = "", string Major = "", string? GpaText = null, string? CreditsText = null, string RoleText = "", string Skills = "", string ResearchAreas = "", string ClassName = "");

public static class StudentGradeExcel
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static IReadOnlyList<StudentGradeImportRow> Read(Stream input)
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
            var rawRowNumber = row.Attribute("r")?.Value;
            if (!int.TryParse(rawRowNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var rowNumber) || rowNumber < 1)
                throw new InvalidDataException("File Excel có số dòng không hợp lệ.");
            var cells = new Dictionary<int, string>();
            foreach (var cell in row.Elements(Main + "c"))
            {
                var reference = cell.Attribute("r")?.Value ?? "";
                var col = ColumnIndex(reference);
                if (col >= 32)
                    throw new InvalidDataException("File Excel có quá nhiều cột được hỗ trợ.");
                var value = cell.Attribute("t")?.Value switch
                {
                    "inlineStr" => string.Concat(cell.Descendants(Main + "t").Select(text => text.Value)),
                    "s" => SharedString(sharedStrings, cell.Element(Main + "v")?.Value),
                    _ => cell.Element(Main + "v")?.Value ?? ""
                };
                if (col >= 0)
                    cells[col] = value.Trim();
            }
            return (Number: rowNumber, Cells: cells);
        }).Where(row => row.Cells.Count > 0).ToList();

        if (rows.Count > 10_001 || rows.Any(row => row.Cells.Count > 32))
            throw new InvalidDataException("File Excel vượt giới hạn số dòng hoặc số cột được hỗ trợ.");
        if (rows.Count == 0)
            throw new InvalidDataException("File Excel chưa có hàng tiêu đề.");
        var header = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var cell in rows[0].Cells)
        {
            var name = Normalize(cell.Value);
            if (name.Length == 0 || !header.TryAdd(name, cell.Key))
                throw new InvalidDataException("File Excel có tên cột bị trống hoặc lặp.");
        }
        var codeColumn = FindHeader(header, "masv", "studentcode", "studentid");
        if (codeColumn < 0)
            throw new InvalidDataException("Cột mã sinh viên chưa có. Hãy dùng mẫu Excel để tải về.");
        var nameColumn = FindHeader(header, "hoten", "fullname", "name");
        var scoreColumn = FindHeader(header, "diem", "score", "grade");
        var noteColumn = FindHeader(header, "ghichu", "note", "comment");
        var emailColumn = FindHeader(header, "email", "mail", "emailtruong");
        var staffCodeColumn = FindHeader(header, "macanbo", "staffcode", "lecturercode");
        var departmentColumn = FindHeader(header, "khoa", "department");
        var majorColumn = FindHeader(header, "nganh", "major");
        var gpaColumn = FindHeader(header, "gpa", "diemtb");
        var creditsColumn = FindHeader(header, "tinchitichluy", "completedcredits", "credits");
        var roleColumn = FindHeader(header, "vaitro", "role");
        var skillsColumn = FindHeader(header, "kynang", "skills");
        var researchColumn = FindHeader(header, "huongnghiencuu", "researchareas");
        var classColumn = FindHeader(header, "lop", "class", "administrativeclass");

        return rows.Skip(1)
            .Select(row => new StudentGradeImportRow(
                row.Number,
                GetCell(row.Cells, codeColumn),
                nameColumn < 0 ? "" : GetCell(row.Cells, nameColumn),
                scoreColumn < 0 || string.IsNullOrWhiteSpace(GetCell(row.Cells, scoreColumn)) ? null : GetCell(row.Cells, scoreColumn),
                noteColumn < 0 ? "" : GetCell(row.Cells, noteColumn),
                emailColumn < 0 ? "" : GetCell(row.Cells, emailColumn),
                staffCodeColumn < 0 ? "" : GetCell(row.Cells, staffCodeColumn),
                departmentColumn < 0 ? "" : GetCell(row.Cells, departmentColumn),
                majorColumn < 0 ? "" : GetCell(row.Cells, majorColumn),
                gpaColumn < 0 ? null : GetCell(row.Cells, gpaColumn),
                creditsColumn < 0 ? null : GetCell(row.Cells, creditsColumn),
                roleColumn < 0 ? "" : GetCell(row.Cells, roleColumn),
                skillsColumn < 0 ? "" : GetCell(row.Cells, skillsColumn),
                researchColumn < 0 ? "" : GetCell(row.Cells, researchColumn),
                classColumn < 0 ? "" : GetCell(row.Cells, classColumn)))
            .Where(row => !string.IsNullOrWhiteSpace(row.StudentCode) || !string.IsNullOrWhiteSpace(row.StaffCode) || !string.IsNullOrWhiteSpace(row.Email))
            .ToList();
    }

    public static bool TryParseDecimal(string text, out decimal value)
    {
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        if (text.Contains(',') && !text.Contains('.'))
            return decimal.TryParse(text, NumberStyles.Number, viCulture, out value)
                || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(text, NumberStyles.Number, viCulture, out value);
    }

    public static byte[] CreateTemplate()
        => CreateTemplate(["MaSV", "HoTen", "Diem", "GhiChu", "Email"]);

    public static byte[] CreateRosterTemplate()
        => CreateTemplate(["MaSV", "HoTen", "Khoa", "Nganh", "Lop", "GPA", "TinChi"]);

    private static byte[] CreateTemplate(string[] headers)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>
                """);
            WriteEntry(archive, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            WriteEntry(archive, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Danh sach SV" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            WriteEntry(archive, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>
                """);

            var row = new XElement(Main + "row", new XAttribute("r", 1), headers.Select((value, index) =>
                new XElement(Main + "c", new XAttribute("r", $"{ColumnName(index)}1"), new XAttribute("t", "inlineStr"),
                    new XElement(Main + "is", new XElement(Main + "t", value)))));
            var sheet = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(Main + "worksheet", new XAttribute(XNamespace.Xmlns + "r", Relationships),
                    new XElement(Main + "sheetData", row)));
            WriteEntry(archive, "xl/worksheets/sheet1.xml", sheet.ToString(SaveOptions.DisableFormatting));
        }
        return output.ToArray();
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
        if (entry is null)
            return [];
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        return doc.Root?.Elements(Main + "si")
            .Select(item => string.Concat(item.Descendants(Main + "t").Select(text => text.Value))).ToList() ?? [];
    }

    private static string SharedString(IReadOnlyList<string> strings, string? index) =>
        int.TryParse(index, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0 && value < strings.Count ? strings[value] : "";

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        var found = false;
        foreach (var ch in reference)
        {
            if (!char.IsLetter(ch))
                break;
            found = true;
            index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }
        return found ? index - 1 : -1;
    }

    private static string ColumnName(int index)
    {
        var result = new StringBuilder();
        for (var value = index + 1; value > 0; value = (value - 1) / 26)
            result.Insert(0, (char)('A' + (value - 1) % 26));
        return result.ToString();
    }

    private static string Normalize(string value) => new string(value.Normalize(NormalizationForm.FormD)
        .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
        .Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static int FindHeader(IReadOnlyDictionary<string, int> headers, params string[] names) =>
        names.Select(name => headers.GetValueOrDefault(name, -1)).FirstOrDefault(index => index >= 0, -1);

    private static string GetCell(IReadOnlyDictionary<int, string> cells, int index) =>
        cells.GetValueOrDefault(index, "");

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content.Trim());
    }
}
