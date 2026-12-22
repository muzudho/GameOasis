namespace KifuwarabeGo2026.GameOasis.Storage.GameServerSelector;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.GameServerSelector;

/// <summary>New connectors need only a definition JSON and a data path, not a game-specific UI/store.</summary>
public sealed class JsonGameServerCatalog(GameServerCatalogDefinition definition,string path):IGameServerCatalog
{
    private readonly FileCatalogDocumentStore _documents=new();
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){WriteIndented=true};
    public GameServerCatalogDefinition Definition=>definition;
    public string StoragePath=>path;
    public GameServerEntry Create()=>new(Guid.NewGuid().ToString("N"),definition.Properties.Fields.Where(f=>f.Type!="action").ToDictionary(f=>f.Id,f=>f.DefaultValue));
    public IReadOnlyList<GameServerEntry> Load()
    {
        if(!_documents.Exists(path))return Array.Empty<GameServerEntry>();
        var document=JsonSerializer.Deserialize<Document>(_documents.ReadAllText(path),Json) ?? throw new FormatException("Invalid server catalog.");
        if(document.SchemaVersion!=1 || document.FormId!=definition.Properties.Id || document.Entries is null)throw new FormatException("Server catalog definition mismatch.");
        return document.Entries;
    }
    public void Save(IReadOnlyList<GameServerEntry> entries)
    {
        if(entries.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()!=entries.Count)throw new FormatException("Duplicate server ID.");
        foreach(var entry in entries)if(definition.Properties.ValidateDraft(entry.Values) is { } error)throw new FormatException(error);
        _documents.WriteAllText(path,JsonSerializer.Serialize(new Document(1,definition.Properties.Id,entries.Select(e=>e with{TemplateId=null}).ToArray()),Json));
    }
    private sealed record Document(int SchemaVersion,string FormId,GameServerEntry[] Entries);
}
