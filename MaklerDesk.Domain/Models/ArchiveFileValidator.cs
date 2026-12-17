using System.IO.Compression;
namespace MaklerDesk.Models;
public static class ArchiveFileValidator
{
    public static void ValidateFile(string extension, byte[] bytes)
    {
        if (!ArchiveOptions.Extensions.Contains(extension) || bytes.Length == 0 || bytes.Length > ArchiveOptions.MaxBytes)
              throw new InvalidOperationException("Nur PDF, DOCX oder XLSX bis 10 MB sind erlaubt.");

        if (extension == ".pdf")
        {
            if (!bytes.AsSpan().StartsWith("%PDF-"u8))
                throw new InvalidOperationException("Die Datei ist kein gültiges PDF.");

            return;
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var entry = extension == ".docx" ? "word/document.xml" : "xl/workbook.xml";

            if (zip.GetEntry("[Content_Types].xml") is null || zip.GetEntry(entry) is null ||
                zip.Entries.Count > 2000 || zip.Entries.Sum(e => e.Length) > 100L * 1024 * 1024)

                throw new InvalidDataException();
        }
        catch (InvalidDataException)
        {
            throw new InvalidOperationException("Die Office-Datei ist ungültig oder zu groß.");
        }
    }
}
