using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using MaklerDesk.Models;
using MaklerDesk.Application;

namespace MaklerDesk.Infrastructure.Persistence;

internal sealed class ArchiveStore : IArchiveReadStore, IArchiveWriteStore
{
    private readonly string _root;
    private readonly string _samples;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true };
    private List<ArchiveDocument> _documents = [];
    private string IndexPath => Path.Combine(_root, "index.json");

    public ArchiveStore(IWebHostEnvironment env, IConfiguration config)
    {
        _root = Path.GetFullPath(config["Archive:Path"] ?? "App_Data", env.ContentRootPath);
        _samples = Path.Combine(env.ContentRootPath, "SampleData");
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        if (File.Exists(IndexPath))
        {
            _documents = JsonSerializer.Deserialize<List<ArchiveDocument>>(
                await File.ReadAllTextAsync(IndexPath), _json) ?? [];
            return;
        }
        var samples = new (string File, string Title, string Category, string Dept, string Owner, string Status)[]
        {
            ("Versicherungsschein.pdf", "Versicherungsschein – Haftpflicht", "Vertrag", "Verwaltung", "Demo-Makler", "Freigegeben"),
            ("Provisionsuebersicht.xlsx", "Provisionsübersicht (Demo)", "Bericht", "Finanzen", "Demo-Makler", "In Prüfung"),
            ("Beratungsprotokoll.docx", "Beratungsprotokoll – Muster", "Korrespondenz", "Verwaltung", "Demo-Makler", "Entwurf"),
            ("Schadenmeldung.pdf", "Schadenmeldung – Muster", "Korrespondenz", "Verwaltung", "Demo-Makler", "Freigegeben"),
            ("Kundenanschreiben.docx", "Kundenanschreiben – Muster", "Korrespondenz", "Verwaltung", "Demo-Makler", "In Prüfung"),
            ("Vertragsliste.xlsx", "Vertragsliste (Demo)", "Bericht", "Verwaltung", "Demo-Makler", "Archiviert")
        };

        foreach (var s in samples)
        {
            if (!File.Exists(Path.Combine(_samples, s.File))) continue;
            var bytes = await File.ReadAllBytesAsync(Path.Combine(_samples, s.File));
            var now = DateTime.Now.AddDays(-_documents.Count);
            var id = Guid.NewGuid();
            var extension = Path.GetExtension(s.File).ToLowerInvariant();
            var doc = new ArchiveDocument(id, $"ARC-{_documents.Count + 1:0000}", s.Title,
                s.Category, s.Dept, s.Owner, s.Status, s.File, extension, now, now,
                "Fiktives Beispieldokument", [new(1, now, bytes.Length, "Erstfassung")]);
            await WriteFileAsync(doc, 1, bytes);
            _documents.Add(doc);
        }
        await WriteIndexAsync(_documents);
    }

    public async Task<List<ArchiveDocument>> ListAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try { return _documents.OrderByDescending(x => x.UpdatedAt).Select(Copy).ToList(); }
        finally { _gate.Release(); }
    }

    public async Task<ArchiveDocument?> FindAsync(Guid id, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try { var doc = _documents.Find(d => d.Id == id); return doc is null ? null : Copy(doc); }
        finally { _gate.Release(); }
    }

    public async Task<ArchiveDocument> CreateAsync(NewDocument request, string fileName, byte[] bytes, CancellationToken ct)
    {
        fileName = Path.GetFileName(fileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 180)
            throw new InvalidOperationException("Ungültiger Dateiname.");
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        ArchiveFileValidator.ValidateFile(extension, bytes);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 150 ||
            string.IsNullOrWhiteSpace(request.Owner) || request.Owner.Length > 100 ||
            request.Notes.Length > 1000 || !ArchiveOptions.Categories.Contains(request.Category) ||
            !ArchiveOptions.Departments.Contains(request.Department))
            throw new InvalidOperationException("Bitte prüfen Sie die Dokumentdaten.");

        await _gate.WaitAsync(ct);
        try
        {
            var now = DateTime.Now;
            var number = _documents.Count == 0 ? 1 : _documents.Max(x => int.Parse(x.Reference[4..])) + 1;
            var doc = new ArchiveDocument(Guid.NewGuid(), $"ARC-{number:0000}", request.Title.Trim(),
                request.Category, request.Department, request.Owner.Trim(), "Entwurf", fileName, extension,
                now, now, request.Notes.Trim(), [new(1, now, bytes.Length, "Erstfassung")]);
            await WriteFileAsync(doc, 1, bytes);
            await CommitAsync([.. _documents, doc]);
            return Copy(doc);
        }
        finally { _gate.Release(); }
    }

    public async Task<ArchiveDocument> AddVersionAsync(Guid id, int expectedVersion, byte[] bytes, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var doc = Require(id);
            if (doc.Status == "Archiviert") throw new InvalidOperationException("Archivierte Dokumente sind schreibgeschützt.");
            if (doc.Version != expectedVersion)
                throw new InvalidOperationException("Eine neuere Version existiert. Bitte laden Sie das Dokument neu.");
            ArchiveFileValidator.ValidateFile(doc.Extension, bytes);
            var next = doc.Version + 1;
            var now = DateTime.Now;
            var updated = doc with { UpdatedAt = now, Status = "Entwurf",
                Versions = [.. doc.Versions, new(next, now, bytes.Length, "Bearbeitung im Editor")] };
            await WriteFileAsync(updated, next, bytes);
            await CommitAsync(_documents.Select(d => d.Id == id ? updated : d).ToList());
            return Copy(updated);
        }
        finally { _gate.Release(); }
    }

    public async Task<ArchiveDocument> UpdateStatusAsync(Guid id, string status, CancellationToken ct)
    {
        if (!ArchiveOptions.Statuses.Contains(status)) throw new InvalidOperationException("Ungültiger Status.");
        await _gate.WaitAsync(ct);
        try
        {
            var doc = Require(id);
            var updated = doc with { Status = status, UpdatedAt = DateTime.Now };
            await CommitAsync(_documents.Select(d => d.Id == id ? updated : d).ToList());
            return Copy(updated);
        }
        finally { _gate.Release(); }
    }

    public async Task<ArchiveFile?> ReadVersionAsync(Guid id, int version, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var doc = _documents.Find(d => d.Id == id);
            if (doc is null || !doc.Versions.Any(v => v.Number == version)) return null;
            var path = VersionPath(doc, version);
            if (!File.Exists(path)) return null;
            return new(await File.ReadAllBytesAsync(path), ArchiveOptions.ContentType(doc.Extension), doc.FileName);
        }
        finally { _gate.Release(); }
    }

    private ArchiveDocument Require(Guid id) => _documents.Find(x => x.Id == id)
        ?? throw new InvalidOperationException("Dokument nicht gefunden.");
    private static ArchiveDocument Copy(ArchiveDocument document) => document with { Versions = [.. document.Versions] };
    private string VersionPath(ArchiveDocument d, int version) => Path.Combine(_root, d.Id.ToString("N"), $"v{version}{d.Extension}");

    private async Task WriteFileAsync(ArchiveDocument doc, int version, byte[] bytes)
    {
        var path = VersionPath(doc, version);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path + ".tmp", bytes);
        File.Move(path + ".tmp", path, true);
    }

    private async Task WriteIndexAsync(List<ArchiveDocument> data)
    {
        await File.WriteAllTextAsync(IndexPath + ".tmp", JsonSerializer.Serialize(data, _json));
        File.Move(IndexPath + ".tmp", IndexPath, true);
    }

    private async Task CommitAsync(List<ArchiveDocument> data)
    {
        await WriteIndexAsync(data);
        _documents = data;
    }

}
