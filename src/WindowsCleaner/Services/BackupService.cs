using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services;

public sealed class BackupService
{
    private readonly ConfigService _config;
    private readonly LogService _log;

    public BackupService(ConfigService config, LogService log)
    {
        _config = config;
        _log = log;
    }

    public string CreateRegistryBackup(IEnumerable<RegistryIssue> issues)
    {
        var dir = _config.BackupDirectory;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"registry-backup-{DateTime.Now:yyyyMMdd-HHmmss}.reg");

        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();

        var keys = issues
            .Select(i => (i.Hive, i.KeyPath))
            .Distinct()
            .ToList();

        foreach (var (hiveName, keyPath) in keys)
        {
            try
            {
                using var key = OpenKey(hiveName, keyPath, writable: false);
                if (key is null)
                    continue;

                ExportKey(sb, hiveName, keyPath, key);
            }
            catch (Exception ex)
            {
                _log.Warn($"Backup skip {hiveName}\\{keyPath}: {ex.Message}");
            }
        }

        File.WriteAllText(path, sb.ToString(), Encoding.Unicode);
        _log.Success($"Registry backup saved: {path}");
        return path;
    }

    public static RegistryKey? OpenKey(string hiveName, string keyPath, bool writable)
    {
        var hive = hiveName.ToUpperInvariant() switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
            "HKCR" or "HKEY_CLASSES_ROOT" => Registry.ClassesRoot,
            "HKU" or "HKEY_USERS" => Registry.Users,
            _ => null
        };

        return hive?.OpenSubKey(keyPath, writable);
    }

    private static void ExportKey(StringBuilder sb, string hiveName, string keyPath, RegistryKey key)
    {
        var full = $"{NormalizeHive(hiveName)}\\{keyPath}";
        sb.AppendLine($"[{full}]");

        foreach (var name in key.GetValueNames())
        {
            var value = key.GetValue(name);
            var kind = key.GetValueKind(name);
            var displayName = string.IsNullOrEmpty(name) ? "@" : $"\"{Escape(name)}\"";

            switch (kind)
            {
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString:
                    sb.AppendLine($"{displayName}=\"{Escape(value?.ToString() ?? "")}\"");
                    break;
                case RegistryValueKind.DWord:
                    sb.AppendLine($"{displayName}=dword:{Convert.ToInt32(value):x8}");
                    break;
                case RegistryValueKind.QWord:
                    var bytes = BitConverter.GetBytes(Convert.ToInt64(value));
                    sb.AppendLine($"{displayName}=hex(b):{string.Join(",", bytes.Select(b => b.ToString("x2")))}");
                    break;
                case RegistryValueKind.Binary when value is byte[] bin:
                    sb.AppendLine($"{displayName}=hex:{string.Join(",", bin.Select(b => b.ToString("x2")))}");
                    break;
                case RegistryValueKind.MultiString when value is string[] multi:
                    var encoded = Encoding.Unicode.GetBytes(string.Join("\0", multi) + "\0\0");
                    sb.AppendLine($"{displayName}=hex(7):{string.Join(",", encoded.Select(b => b.ToString("x2")))}");
                    break;
            }
        }

        sb.AppendLine();
    }

    private static string NormalizeHive(string hive) => hive.ToUpperInvariant() switch
    {
        "HKLM" => "HKEY_LOCAL_MACHINE",
        "HKCU" => "HKEY_CURRENT_USER",
        "HKCR" => "HKEY_CLASSES_ROOT",
        "HKU" => "HKEY_USERS",
        _ => hive
    };

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
