using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class UninstallService
{
    private readonly LogService _log;

    public UninstallService(LogService log) => _log = log;

    public Task<IReadOnlyList<InstalledProgram>> GetProgramsAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var list = new List<InstalledProgram>();
            ReadHive(list, Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", ct);
            ReadHive(list, Registry.LocalMachine,
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", ct);
            ReadHive(list, Registry.CurrentUser,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", ct);

            return (IReadOnlyList<InstalledProgram>)list
                .Where(p => !string.IsNullOrWhiteSpace(p.Name))
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(p => p.Name)
                .ToList();
        }, ct);

    public Task<bool> UninstallAsync(InstalledProgram program, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var cmd = !string.IsNullOrWhiteSpace(program.QuietUninstallString)
                ? program.QuietUninstallString
                : program.UninstallString;

            if (string.IsNullOrWhiteSpace(cmd))
            {
                _log.Warn($"No uninstall string for {program.Name}");
                return false;
            }

            try
            {
                var (file, args) = SplitCommand(cmd);
                var psi = new ProcessStartInfo
                {
                    FileName = file,
                    Arguments = args,
                    UseShellExecute = true
                };

                var directory = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    psi.WorkingDirectory = directory;

                Process.Start(psi);
                _log.Info($"Started uninstall: {program.Name}");
                return true;
            }
            catch (Exception ex)
            {
                _log.Error($"Uninstall failed: {ex.Message}");
                return false;
            }
        }, ct);

    public void OpenLocation(InstalledProgram program)
    {
        var path = program.InstallLocation;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            _log.Warn($"Install location not found for {program.Name}");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }

    private static void ReadHive(List<InstalledProgram> list, RegistryKey hive, string path, CancellationToken ct)
    {
        using var key = hive.OpenSubKey(path);
        if (key is null) return;

        foreach (var subName in key.GetSubKeyNames())
        {
            ct.ThrowIfCancellationRequested();
            using var sub = key.OpenSubKey(subName);
            if (sub is null) continue;
            if (sub.GetValue("SystemComponent") is int sc && sc == 1)
                continue;
            if (sub.GetValue("ReleaseType") is string rt &&
                rt.Contains("Update", StringComparison.OrdinalIgnoreCase))
                continue;

            var name = sub.GetValue("DisplayName") as string;
            if (string.IsNullOrWhiteSpace(name))
                continue;

            long size = 0;
            if (sub.GetValue("EstimatedSize") is int kb)
                size = kb * 1024L;

            list.Add(new InstalledProgram
            {
                Name = name,
                Publisher = sub.GetValue("Publisher") as string ?? "",
                Version = sub.GetValue("DisplayVersion") as string ?? "",
                InstallLocation = sub.GetValue("InstallLocation") as string ?? "",
                UninstallString = sub.GetValue("UninstallString") as string ?? "",
                QuietUninstallString = sub.GetValue("QuietUninstallString") as string ?? "",
                EstimatedSizeBytes = size,
                RegistryKey = $"{path}\\{subName}"
            });
        }
    }

    /// <summary>
    /// Splits an uninstall command into an executable and its arguments.
    /// Registry strings often omit quotes around paths such as
    /// C:\Program Files\Vendor\App\uninstall.exe /S, which must not be cut at the first space.
    /// </summary>
    private static (string File, string Args) SplitCommand(string command)
    {
        command = Environment.ExpandEnvironmentVariables(command.Trim());
        if (command.Length == 0)
            return ("", "");

        if (command[0] == '"')
        {
            var end = command.IndexOf('"', 1);
            if (end > 1)
                return (command[1..end], command[(end + 1)..].Trim());
        }

        if (IsExistingFile(command))
            return (command, "");

        // Longest existing prefix, so "C:\Program Files\...\uninstall.exe /S"
        // stays one path instead of becoming the process name "C:\Program".
        for (var i = command.Length - 1; i > 0; i--)
        {
            if (command[i] != ' ')
                continue;

            var candidate = command[..i];
            if (!IsExistingFile(candidate))
                continue;

            return (candidate, command[(i + 1)..].Trim());
        }

        var exeEnd = IndexOfFirstExecutable(command);
        if (exeEnd > 0)
            return (command[..exeEnd].Trim().Trim('"'), command[exeEnd..].Trim().TrimStart('"'));

        var space = command.IndexOf(' ');
        return space > 0
            ? (command[..space], command[(space + 1)..])
            : (command, "");
    }

    private static int IndexOfFirstExecutable(string command)
    {
        string[] extensions = [".exe", ".msi", ".bat", ".cmd", ".com"];
        var best = -1;
        foreach (var ext in extensions)
        {
            var index = command.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                continue;

            var end = index + ext.Length;
            if (end < command.Length && command[end] is not (' ' or '"'))
                continue;

            if (best < 0 || end < best)
                best = end;
        }

        return best;
    }

    private static bool IsExistingFile(string path)
    {
        try
        {
            return path.Length > 0 && File.Exists(path);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
