using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SansCloud.Chat.Gui.Services;

public static class TranscriptFormatter
{
    private const int MaxPreviewBytes = 2 * 1024 * 1024; // 2 MB cap for UI responsiveness
    private static readonly JsonSerializerOptions IndentedOptions = new() { WriteIndented = true };

    public static Task<string> LoadReadablePreviewAsync(string filePath)
        => Task.Run(() => LoadReadablePreview(filePath));

    public static string LoadReadablePreview(string filePath)
    {
        var info = new FileInfo(filePath);
        if (!info.Exists)
            return "File not found.";

        string raw = ReadUpToLimit(filePath, info.Length, out bool truncated);
        string ext = Path.GetExtension(filePath).ToLowerInvariant();

        string formatted = ext switch
        {
            ".jsonl" => FormatJsonl(raw),
            ".json" => FormatJson(raw),
            _ => raw
        };

        if (truncated)
        {
            formatted += $"\n\n--- [Preview truncated at {MaxPreviewBytes / 1024 / 1024} MB; total size: {info.Length:N0} bytes] ---";
        }

        return formatted;
    }

    private static string ReadUpToLimit(string path, long totalLength, out bool truncated)
    {
        truncated = totalLength > MaxPreviewBytes;
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        int toRead = (int)Math.Min(totalLength, MaxPreviewBytes);
        byte[] buffer = new byte[toRead];
        int totalRead = 0;
        while (totalRead < toRead)
        {
            int read = fs.Read(buffer, totalRead, toRead - totalRead);
            if (read == 0) break;
            totalRead += read;
        }
        return Encoding.UTF8.GetString(buffer, 0, totalRead);
    }

    private static string FormatJson(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc.RootElement, IndentedOptions);
        }
        catch
        {
            return raw;
        }
    }

    private static string FormatJsonl(string raw)
    {
        var sb = new StringBuilder();
        using var reader = new StringReader(raw);
        string? line;
        int idx = 0;

        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            idx++;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;

                string role = TryGetString(root, "source") ?? TryGetString(root, "role") ?? TryGetString(root, "type") ?? "ENTRY";
                string ts = TryGetString(root, "created_at") ?? TryGetString(root, "timestamp") ?? "";
                string content = TryGetString(root, "content") ?? TryGetString(root, "text") ?? TryGetString(root, "message") ?? line;

                sb.AppendLine($"[{idx}] {(string.IsNullOrEmpty(ts) ? "" : ts + " | ")}{role}");
                sb.AppendLine(content);
                sb.AppendLine(new string('-', 60));
            }
            catch
            {
                sb.AppendLine($"[{idx}] {line}");
            }
        }

        return sb.Length > 0 ? sb.ToString() : raw;
    }

    private static string? TryGetString(JsonElement el, string propName)
    {
        if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(propName, out var val))
        {
            return val.ValueKind == JsonValueKind.String ? val.GetString() : val.ToString();
        }
        return null;
    }
}
