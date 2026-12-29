using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SansCloud.Chat.Gui.Models;
using SansCloud.Chat.Gui.Services;

namespace SansCloud.Chat.Gui;

public partial class MainWindow : Window
{
    private readonly string _projectRoot;
    private readonly string _scriptsRoot;
    private readonly string _backupRoot;
    private readonly string _detectedJsonPath;
    private readonly Dictionary<string, DetectedSystem> _systemsByFolder = new(StringComparer.OrdinalIgnoreCase);
    private string? _currentSqlitePath;
    private int _previewLoadVersion;

    // C# 15 (.NET 11) collection expression arguments (`with(...)`):
    // passes StringComparer.OrdinalIgnoreCase directly into the HashSet constructor inline.
    private static readonly HashSet<string> SqliteExtensions =
        [with(StringComparer.OrdinalIgnoreCase), ".vscdb", ".db", ".sqlite", ".sqlite3"];

    public MainWindow()
    {
        InitializeComponent();
        _projectRoot = ResolveProjectRoot();
        _scriptsRoot = Path.Combine(_projectRoot, "Scripts");
        _backupRoot = Path.Combine(_projectRoot, "Data", "BackupChat");
        _detectedJsonPath = Path.Combine(_projectRoot, "Data", "InspectAI", "detected_paths.json");

        string logPath = GuiLogger.Initialize(_projectRoot);
        AppendLog($"Diagnostic log: {logPath}");
        LoadAllData();
    }

    private static string ResolveProjectRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Scripts", "known_paths_registry.json")) ||
                File.Exists(Path.Combine(dir.FullName, "SansCloud.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    private void LoadAllData()
    {
        TxtWorkspaceStatus.Text = $"Root: {_projectRoot}";
        LoadDetectedMetadata();
        LoadBackupTree();
    }

    private void LoadDetectedMetadata()
    {
        _systemsByFolder.Clear();
        if (!File.Exists(_detectedJsonPath)) return;

        try
        {
            string json = File.ReadAllText(_detectedJsonPath);
            var doc = JsonSerializer.Deserialize<DetectedPathsDocument>(json);
            if (doc?.Systems is null) return;

            foreach (var sys in doc.Systems)
            {
                if (!string.IsNullOrEmpty(sys.FolderName))
                {
                    _systemsByFolder[sys.FolderName] = sys;
                }
            }
        }
        catch (Exception ex)
        {
            AppendLog($"Failed to read detected_paths.json: {ex.Message}");
        }
    }

    private void LoadBackupTree()
    {
        if (!Directory.Exists(_backupRoot))
        {
            TreeFolders.ItemsSource = Array.Empty<FolderNode>();
            return;
        }

        var roots = new List<FolderNode>();
        foreach (var dir in Directory.GetDirectories(_backupRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            string folderName = Path.GetFileName(dir);
            roots.Add(BuildFolderNode(dir, folderName, depth: 0));
        }
        TreeFolders.ItemsSource = roots;
    }

    private static FolderNode BuildFolderNode(string path, string systemFolderName, int depth)
    {
        var node = new FolderNode
        {
            Name = Path.GetFileName(path),
            FullPath = path,
            SystemFolderName = systemFolderName
        };

        if (depth < 8)
        {
            try
            {
                foreach (var sub in Directory.GetDirectories(path).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    node.Children.Add(BuildFolderNode(sub, systemFolderName, depth + 1));
                }
            }
            catch
            {
                // Ignore inaccessible subdirectories
            }
        }

        return node;
    }

    private void TreeFolders_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not FolderNode node) return;

        GuiLogger.Info($"Tree selected: '{node.FullPath}' (system='{node.SystemFolderName}')");
        UpdateSystemHeader(node.SystemFolderName, node.FullPath);
        LoadFilesForFolder(node.FullPath);
    }

    private void TreeFolders_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep is not null && dep is not TreeViewItem)
        {
            dep = VisualTreeHelper.GetParent(dep);
        }
        if (dep is TreeViewItem item)
        {
            item.IsSelected = true;
            item.Focus();
        }
    }

    private void MenuCopyNodePath_Click(object sender, RoutedEventArgs e)
    {
        if (TreeFolders.SelectedItem is not FolderNode node) return;
        Clipboard.SetText(node.FullPath);
        GuiLogger.Info($"Copied node path to clipboard: '{node.FullPath}'");
        AppendLog($"Copied path: {node.FullPath}");
    }

    private void BtnCopyHeader_Click(object sender, RoutedEventArgs e)
    {
        string summary = $"{TxtSystemHeader.Text}{Environment.NewLine}{TxtSystemMeta.Text}".Trim();
        if (string.IsNullOrWhiteSpace(summary)) return;
        Clipboard.SetText(summary);
        GuiLogger.Info($"Copied center header info to clipboard: {summary}");
        AppendLog("Copied system info & path to clipboard.");
    }

    private void MenuCopyTailCommand_Click(object sender, RoutedEventArgs e)
    {
        if (TreeFolders.SelectedItem is FolderNode node)
        {
            CopyLiveTailCommandForBackupPath(node.SystemFolderName, node.FullPath, isDirectory: true);
        }
    }

    private void MenuCopyFileTailCommand_Click(object sender, RoutedEventArgs e)
    {
        if (GridFiles.SelectedItem is BackupFileItem fileItem && TreeFolders.SelectedItem is FolderNode node)
        {
            CopyLiveTailCommandForBackupPath(node.SystemFolderName, fileItem.FullPath, isDirectory: false);
        }
    }

    private void BtnCopyTail_Click(object sender, RoutedEventArgs e)
    {
        if (GridFiles.SelectedItem is BackupFileItem fileItem && TreeFolders.SelectedItem is FolderNode fileNode)
        {
            CopyLiveTailCommandForBackupPath(fileNode.SystemFolderName, fileItem.FullPath, isDirectory: false);
            return;
        }
        if (TreeFolders.SelectedItem is FolderNode node)
        {
            CopyLiveTailCommandForBackupPath(node.SystemFolderName, node.FullPath, isDirectory: true);
        }
    }

    private void CopyLiveTailCommandForBackupPath(string systemFolderName, string backupPath, bool isDirectory)
    {
        string? livePath = ResolveLiveSourcePath(systemFolderName, backupPath, isDirectory);
        if (string.IsNullOrWhiteSpace(livePath))
        {
            AppendLog($"Could not map '{backupPath}' to a live source path in detected_paths.json.");
            return;
        }

        string cmd = $"Get-Content -Path \"{livePath}\" -Wait -Tail 20";
        Clipboard.SetText(cmd);
        GuiLogger.Info($"Copied live tail command: {cmd}");
        AppendLog($"Copied live tail command: {cmd}");
    }

    private string? ResolveLiveSourcePath(string systemFolderName, string backupPath, bool isDirectory)
    {
        if (!_systemsByFolder.TryGetValue(systemFolderName, out var sys))
            return null;

        string sysBackupRoot = Path.Combine(_backupRoot, systemFolderName);
        if (!backupPath.StartsWith(sysBackupRoot, StringComparison.OrdinalIgnoreCase))
            return null;

        string rel = backupPath[sysBackupRoot.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var orderedMappings = sys.Mappings
            .Where(m => !string.IsNullOrWhiteSpace(m.SubDir) && !string.IsNullOrWhiteSpace(m.Source))
            .OrderByDescending(m => m.SubDir.Length);

        foreach (var map in orderedMappings)
        {
            string sub = map.SubDir.Trim('\\', '/');
            if (rel.Equals(sub, StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith(sub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                string remainder = rel.Length > sub.Length
                    ? rel[sub.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    : "";
                string livePath = string.IsNullOrEmpty(remainder) ? map.Source : Path.Combine(map.Source, remainder);

                if (isDirectory)
                {
                    string transcriptCandidate = Path.Combine(livePath, "transcript.jsonl");
                    if (File.Exists(transcriptCandidate))
                        return transcriptCandidate;
                }
                return livePath;
            }
        }

        return sys.Mappings.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Source))?.Source;
    }

    private void UpdateSystemHeader(string systemFolderName, string currentPath)
    {
        if (_systemsByFolder.TryGetValue(systemFolderName, out var sys))
        {
            string status = sys.Detected ? "Detected" : "Not present";
            TxtSystemHeader.Text = $"{sys.AppName} ({status})";
            TxtSystemMeta.Text = $"Last Used: {sys.LastUsed} | Folder: {currentPath}";
        }
        else
        {
            TxtSystemHeader.Text = systemFolderName;
            TxtSystemMeta.Text = $"Folder: {currentPath}";
        }
    }

    private void LoadFilesForFolder(string folderPath)
    {
        ClearPreviewPanes();

        try
        {
            var files = new DirectoryInfo(folderPath)
                .EnumerateFiles()
                .OrderByDescending(fi => fi.LastWriteTime)
                .ToArray();

            // C# 15 (.NET 11) collection expression argument: pre-sizes List<T>(capacity) inline.
            List<BackupFileItem> items = [with(capacity: files.Length)];

            foreach (var fi in files)
            {
                bool isSqlite = SqliteExtensions.Contains(fi.Extension)
                    || fi.Name.Contains(".vscdb", StringComparison.OrdinalIgnoreCase);

                items.Add(new BackupFileItem
                {
                    Name = fi.Name,
                    Kind = isSqlite ? "SQLite" : (string.IsNullOrEmpty(fi.Extension) ? "File" : fi.Extension.TrimStart('.').ToUpperInvariant()),
                    SizeFormatted = FormatSize(fi.Length),
                    LastModified = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),
                    FullPath = fi.FullName,
                    IsSqlite = isSqlite
                });
            }
            GuiLogger.Info($"Loaded {items.Count} file(s) from '{folderPath}'.");
            GridFiles.ItemsSource = items;
        }
        catch (Exception ex)
        {
            GuiLogger.Error($"Error listing files in '{folderPath}'", ex);
            AppendLog($"Error listing files: {ex.Message}");
            GridFiles.ItemsSource = Array.Empty<BackupFileItem>();
        }
    }

    private void ClearPreviewPanes()
    {
        _previewLoadVersion++;
        _currentSqlitePath = null;
        TxtPreview.Clear();
        CmbSqliteTables.ItemsSource = null;
        GridSqlite.ItemsSource = null;
        TxtSqliteInfo.Text = "";
    }

    private async void GridFiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridFiles.SelectedItem is not BackupFileItem item) return;

        int loadVersion = ++_previewLoadVersion;
        GuiLogger.Info($"File selected: '{item.FullPath}' (Kind={item.Kind}, IsSqlite={item.IsSqlite})");

        FilePreviewResult result = await LoadFilePreviewAsync(item);
        if (loadVersion != _previewLoadVersion) return;

        // C# 15 (.NET 11) exhaustive union switch: compiler verifies all union cases are handled.
        switch (result)
        {
            case TextPreview text:
                TxtPreview.Text = text.Content;
                TabsViewer.SelectedItem = TabText;
                break;

            case SqlitePreview sqlite:
                _currentSqlitePath = sqlite.DbPath;
                CmbSqliteTables.ItemsSource = sqlite.Tables;
                GridSqlite.ItemsSource = null;
                if (sqlite.Tables.Count > 0)
                {
                    CmbSqliteTables.SelectedIndex = 0;
                }
                else
                {
                    TxtSqliteInfo.Text = "No tables found.";
                }
                TabsViewer.SelectedItem = TabSqlite;
                break;

            case PreviewError err:
                TxtSqliteInfo.Text = err.Message;
                TxtPreview.Text = err.Message;
                AppendLog(err.Message);
                break;
        }
    }

    private static async Task<FilePreviewResult> LoadFilePreviewAsync(BackupFileItem item)
    {
        try
        {
            if (item.IsSqlite)
            {
                var tables = await Task.Run(() => SqliteReaderService.GetTableNames(item.FullPath));
                GuiLogger.Info($"SQLite opened '{item.FullPath}': {tables.Count} table(s) [{string.Join(", ", tables)}]");
                return new SqlitePreview(item.FullPath, tables);
            }

            string content = await TranscriptFormatter.LoadReadablePreviewAsync(item.FullPath);
            return new TextPreview(content);
        }
        catch (Exception ex)
        {
            GuiLogger.Error($"Preview load failed for '{item.FullPath}'", ex);
            return new PreviewError($"Error loading {Path.GetFileName(item.FullPath)}: {ex.Message}");
        }
    }

    private async void CmbSqliteTables_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_currentSqlitePath is null || CmbSqliteTables.SelectedItem is not string tableName) return;

        string dbPath = _currentSqlitePath;
        int loadVersion = _previewLoadVersion;
        TxtSqliteInfo.Text = $"Loading '{tableName}'...";

        try
        {
            var dt = await Task.Run(() => SqliteReaderService.ReadTablePreview(dbPath, tableName, 200));
            if (loadVersion != _previewLoadVersion) return;

            GridSqlite.ItemsSource = dt.DefaultView;
            TxtSqliteInfo.Text = $"Showing up to 200 rows ({dt.Rows.Count} loaded)";
            GuiLogger.Info($"SQLite table '{tableName}' loaded {dt.Rows.Count} row(s) from '{dbPath}'.");
        }
        catch (Exception ex)
        {
            GuiLogger.Error($"SQLite table read failed for '{tableName}' in '{dbPath}'", ex);
            TxtSqliteInfo.Text = $"Error reading table: {ex.Message}";
            AppendLog($"SQLite table error ({tableName}): {ex.Message}");
        }
    }

    private async void BtnInspect_Click(object sender, RoutedEventArgs e)
        => await RunScriptAsync("inspect_ai_apps.ps1");

    private async void BtnBackup_Click(object sender, RoutedEventArgs e)
    {
        string extraArgs = RbDeep.IsChecked == true ? "-DeepBackup" : "";
        await RunScriptAsync("backup_ai_chats.ps1", extraArgs);
    }

    private async void BtnPrune_Click(object sender, RoutedEventArgs e)
    {
        string scriptPath = Path.Combine(_scriptsRoot, "backup_ai_chats.ps1");
        if (!File.Exists(scriptPath))
        {
            AppendLog($"Script not found: {scriptPath}");
            return;
        }

        SetButtonsEnabled(false);
        AppendLog("Running dry-run cleanup check...");

        try
        {
            var (dryExit, dryOutput) = await ScriptRunnerService.RunPowerShellScriptAsync(scriptPath, _projectRoot, "-PruneNonMatching -DryRun");
            AppendLog(dryOutput.TrimEnd());
            GuiLogger.Info($"Prune dry-run exit={dryExit}\n{dryOutput}");

            int totalToRemove = ParsePruneTotal(dryOutput);
            if (totalToRemove <= 0)
            {
                MessageBox.Show(this, "BackupChat is already clean: 0 non-chat files found.", "Clean Non-Chat Files", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                this,
                $"Found {totalToRemove:N0} non-chat/non-SQLite files in BackupChat\\ that do not match known_paths_registry.json.\n\nRemove them from BackupChat\\? (Source files on C:\\ are never touched.)",
                "Confirm Selective Cleanup",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                AppendLog($"Pruning {totalToRemove:N0} non-matching files...");
                var (pruneExit, pruneOutput) = await ScriptRunnerService.RunPowerShellScriptAsync(scriptPath, _projectRoot, "-PruneNonMatching");
                AppendLog(pruneOutput.TrimEnd());
                GuiLogger.Info($"Prune applied exit={pruneExit}\n{pruneOutput}");
                LoadAllData();
            }
            else
            {
                AppendLog("Cleanup cancelled by user.");
            }
        }
        catch (Exception ex)
        {
            GuiLogger.Error("Prune execution error", ex);
            AppendLog($"Cleanup error: {ex.Message}");
        }
        finally
        {
            SetButtonsEnabled(true);
        }
    }

    private static int ParsePruneTotal(string output)
    {
        foreach (var line in output.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("PRUNE_TOTAL=", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(trimmed["PRUNE_TOTAL=".Length..], out int count))
            {
                return count;
            }
        }
        return 0;
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        LoadAllData();
        AppendLog("Refreshed tree and metadata.");
    }

    private async Task RunScriptAsync(string scriptName, string extraArguments = "")
    {
        string scriptPath = Path.Combine(_scriptsRoot, scriptName);
        if (!File.Exists(scriptPath))
        {
            AppendLog($"Script not found: {scriptPath}");
            return;
        }

        SetButtonsEnabled(false);
        string label = string.IsNullOrWhiteSpace(extraArguments) ? scriptName : $"{scriptName} {extraArguments}";
        AppendLog($"Running {label}...");

        try
        {
            var (exitCode, output) = await ScriptRunnerService.RunPowerShellScriptAsync(scriptPath, _projectRoot, extraArguments);
            AppendLog(output.TrimEnd());
            AppendLog($"{label} finished with exit code {exitCode}.");
            LoadAllData();
        }
        catch (Exception ex)
        {
            GuiLogger.Error($"Execution error on {label}", ex);
            AppendLog($"Execution error: {ex.Message}");
        }
        finally
        {
            SetButtonsEnabled(true);
        }
    }

    private void SetButtonsEnabled(bool enabled)
    {
        BtnInspect.IsEnabled = enabled;
        BtnBackup.IsEnabled = enabled;
        RbStandard.IsEnabled = enabled;
        RbDeep.IsEnabled = enabled;
        BtnPrune.IsEnabled = enabled;
        BtnRefresh.IsEnabled = enabled;
    }

    private void AppendLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        TxtLog.ScrollToEnd();
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        _ => $"{bytes / (1024.0 * 1024.0):F1} MB"
    };
}

