using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace SansCloud.Chat.Gui.Services;

public static class ScriptRunnerService
{
    public static async Task<(int ExitCode, string Output)> RunPowerShellScriptAsync(string scriptPath, string workingDirectory, string extraArguments = "")
    {
        string args = string.IsNullOrWhiteSpace(extraArguments)
            ? $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\""
            : $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" {extraArguments}";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = args,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var process = new Process { StartInfo = psi };
        var sb = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (sb) sb.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (sb) sb.AppendLine("[ERR] " + e.Data);
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        return (process.ExitCode, sb.ToString());
    }
}

