namespace KifuwarabeGo2026.GameOasis.Storage;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;

/// <summary>Versioned per-user connector registrations; never stores credentials.</summary>
public sealed class FileConnectorRegistrationStore : IConnectorRegistrationStore
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly FileCatalogDocumentStore _documents = new();
    public string FilePath { get; }
    public FileConnectorRegistrationStore(string? filePath = null) => FilePath = filePath ?? Path.Combine(
        KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Connectors", "connector-list.json");

    public IReadOnlyList<ConnectorRegistration>? Load()
    {
        if (!_documents.Exists(FilePath)) return null;
        var document = JsonSerializer.Deserialize<Document>(_documents.ReadAllText(FilePath), Options);
        if (document is not { Version: 1, Registrations: not null } ||
            document.Registrations.Any(item => item is null || string.IsNullOrWhiteSpace(item.Id) ||
                string.IsNullOrWhiteSpace(item.DisplayName) || string.IsNullOrWhiteSpace(item.Protocol)) ||
            document.Registrations.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != document.Registrations.Length)
            throw new InvalidDataException("Invalid connector registration document. The existing file has been preserved.");
        return document.Registrations;
    }

    public void Save(IReadOnlyList<ConnectorRegistration> registrations)
    {
        _documents.WriteAllText(FilePath, JsonSerializer.Serialize(new Document(1, registrations.ToArray()), Options));
    }

    private sealed record Document(int Version, ConnectorRegistration[] Registrations);
}
