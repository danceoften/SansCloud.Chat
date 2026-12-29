using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SansCloud.Chat.Gui.Models;

public sealed class DetectedPathsDocument
{
    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; set; } = "";

    [JsonPropertyName("generated_at")]
    public string GeneratedAt { get; set; } = "";

    [JsonPropertyName("systems")]
    public List<DetectedSystem> Systems { get; set; } = [];
}

public sealed class DetectedSystem
{
    [JsonPropertyName("folder_name")]
    public string FolderName { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("app_name")]
    public string AppName { get; set; } = "";

    [JsonPropertyName("type")]
    public string Type { get; set; } = "";

    [JsonPropertyName("backup_enabled")]
    public bool BackupEnabled { get; set; }

    [JsonPropertyName("detected")]
    public bool Detected { get; set; }

    [JsonPropertyName("last_used")]
    public string LastUsed { get; set; } = "-";

    [JsonPropertyName("mappings")]
    public List<DetectedMapping> Mappings { get; set; } = [];
}

public sealed class DetectedMapping
{
    [JsonPropertyName("source")]
    public string Source { get; set; } = "";

    [JsonPropertyName("sub_dir")]
    public string SubDir { get; set; } = "";

    [JsonPropertyName("exists")]
    public bool Exists { get; set; }
}

public sealed class BackupFileItem
{
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "";
    public string SizeFormatted { get; init; } = "";
    public string LastModified { get; init; } = "";
    public string FullPath { get; init; } = "";
    public bool IsSqlite { get; init; }
}

public sealed class FolderNode
{
    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public string SystemFolderName { get; init; } = "";
    public List<FolderNode> Children { get; } = [];
}

// C# 15 (.NET 11) union type: represents a closed set of preview outcomes
// so callers can pattern-match exhaustively without marker interfaces or null flags.
public sealed record TextPreview(string Content);
public sealed record SqlitePreview(string DbPath, List<string> Tables);
public sealed record PreviewError(string Message);
public union FilePreviewResult(TextPreview, SqlitePreview, PreviewError);


