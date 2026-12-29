using System;
using System.IO;
using System.Text;

namespace SansCloud.Chat.Gui.Services;

public static class GuiLogger
{
    private static readonly object _lock = new();
    private static string? _logFilePath;

    public static string Initialize(string projectRoot)
    {
        string logDir = Path.Combine(projectRoot, "Data", "Logs");
        Directory.CreateDirectory(logDir);
        _logFilePath = Path.Combine(logDir, "gui_debug.log");
        Info($"=== Session started (BaseDir={AppContext.BaseDirectory}, ProjectRoot={projectRoot}) ===");
        return _logFilePath;
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null)
    {
        string full = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
        Write("ERROR", full);
    }

    private static void Write(string level, string message)
    {
        if (string.IsNullOrEmpty(_logFilePath)) return;
        string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
        lock (_lock)
        {
            File.AppendAllText(_logFilePath, line, Encoding.UTF8);
        }
    }
}

