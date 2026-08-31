using System.Reflection;

namespace WindowsCleaner;

/// <summary>Product branding and version metadata for Windows Cleaner.</summary>
public static class AppInfo
{
    public const string ProductName = "Windows Cleaner";
    public const string Company = "Skywere Industries";
    public const string Copyright = "Copyright © Skywere Industries";
    public const string Description =
        "Free Windows cleanup and optimization utility. Removes junk files, cleans browsers, " +
        "manages startup items, and more — with no ads, no paywall, and no bloat.";

    public const string ExeFileName = "WindowsCleaner.exe";
    public const string AppDataFolderName = "WindowsCleaner";
    public const string CompanyFolderName = "Skywere Industries";
    public const string ScheduledTaskName = "Windows Cleaner";

    public static string Version
    {
        get
        {
            var asm = Assembly.GetExecutingAssembly();
            var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                var plus = info.IndexOf('+');
                return plus > 0 ? info[..plus] : info;
            }

            return asm.GetName().Version?.ToString(3) ?? "1.0.0";
        }
    }
}
