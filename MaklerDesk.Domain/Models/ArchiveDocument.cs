namespace MaklerDesk.Models;

public sealed record DocumentVersion(int Number, DateTime CreatedAt, long Size, string Note);

public sealed record ArchiveDocument(
    Guid Id, string Reference, string Title, string Category, string Department,
    string Owner, string Status, string FileName, string Extension, DateTime CreatedAt,
    DateTime UpdatedAt, string Notes, List<DocumentVersion> Versions)
{
    public int Version => Versions.Last().Number;
    public string Type => Extension.TrimStart('.').ToUpperInvariant();
    public string SizeLabel => Versions.Last().Size >= 1024 * 1024
        ? $"{Versions.Last().Size / 1024d / 1024d:0.0} MB"
        : $"{Math.Max(1, Versions.Last().Size / 1024d):0} KB";
}

public static class ArchiveOptions
{
    public static readonly string[] Categories = ["Vertrag", "Rechnung", "Bericht", "Korrespondenz", "Sonstiges"];
    public static readonly string[] Departments = ["Finanzen", "Verwaltung", "Personal", "IT", "Vertrieb"];
    public static readonly string[] Statuses = ["Entwurf", "In Prüfung", "Freigegeben", "Archiviert"];
    public static readonly string[] Extensions = [".pdf", ".docx", ".xlsx"];
    public const int MaxBytes = 10 * 1024 * 1024;

    public static string ContentType(string extension) => extension switch
    {
        ".pdf" => "application/pdf",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => "application/octet-stream"
    };
}

public sealed record NewDocument(string Title, string Category, string Department, string Owner, string Notes);

public readonly record struct ArchiveFile(byte[] Bytes, string ContentType, string FileName);
