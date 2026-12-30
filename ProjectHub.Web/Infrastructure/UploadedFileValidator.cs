using System.IO.Compression;

namespace ProjectHub.Web.Infrastructure;

public static class UploadedFileValidator
{
    private static readonly byte[] LegacyWordSignature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] RarSignature = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07];

    public static async Task<bool> HasExpectedContentAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
            return false;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        await using var stream = file.OpenReadStream();

        if (extension == ".rar")
        {
            var header = new byte[8];
            var read = await ReadUpToAsync(stream, header, cancellationToken);
            return read >= 7 && header.AsSpan(0, 6).SequenceEqual(RarSignature)
                && (header[6] == 0x00 || read >= 8 && header[6] == 0x01 && header[7] == 0x00);
        }

        if (extension == ".pdf")
        {
            var header = new byte[Math.Min(1024, (int)file.Length)];
            var read = await ReadUpToAsync(stream, header, cancellationToken);
            return ContainsPdfHeader(header.AsSpan(0, read));
        }

        if (extension == ".doc")
        {
            var header = new byte[LegacyWordSignature.Length];
            var read = await ReadUpToAsync(stream, header, cancellationToken);
            return read == LegacyWordSignature.Length && header.AsSpan().SequenceEqual(LegacyWordSignature);
        }

        if (extension is not (".docx" or ".xlsx" or ".pptx" or ".zip"))
            return false;

        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var uncompressedLength = archive.Entries.Aggregate(0L, (total, entry) => checked(total + entry.Length));
            if (archive.Entries.Count is 0 or > 4096 || uncompressedLength > 100L * 1024 * 1024)
                return false;

            if (extension == ".zip")
                return true;

            var names = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return names.Contains("[Content_Types].xml")
                && (extension == ".docx"
                    ? names.Contains("word/document.xml")
                    : extension == ".xlsx" ? names.Contains("xl/workbook.xml") : names.Contains("ppt/presentation.xml"));
        }
        catch (Exception error) when (error is InvalidDataException or IOException or ArgumentException or OverflowException)
        {
            return false;
        }
    }

    private static async Task<int> ReadUpToAsync(Stream stream, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[total..], cancellationToken);
            if (read == 0)
                break;
            total += read;
        }
        return total;
    }

    private static bool ContainsPdfHeader(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> signature = "%PDF-"u8;
        var searchLength = Math.Min(bytes.Length - signature.Length + 1, 1024 - signature.Length + 1);
        for (var index = 0; index < searchLength; index++)
        {
            if (bytes.Slice(index, signature.Length).SequenceEqual(signature))
                return true;
        }
        return false;
    }
}
