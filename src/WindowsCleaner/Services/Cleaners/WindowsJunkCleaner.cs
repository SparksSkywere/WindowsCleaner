using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Cleaners;

/// <summary>
/// Windows Explorer and system junk. Skips pagefile, hiberfil, WinSxS, and Windows Installer patch cache.
/// </summary>
public sealed class WindowsJunkCleaner : CleanerProviderBase
{
    public override string Id => "windows-junk";
    public override string Category => "Windows";
    public override string DisplayName => "Windows Junk Files";

    public override bool IsEnabledByDefault(AppConfig config) =>
        config.Clean.CleanTemp || config.Clean.CleanRecycleBin || config.Clean.CleanThumbnails ||
        config.Clean.CleanDeliveryOptimization || config.Clean.CleanErrorReports ||
        config.Clean.CleanMemoryDumps || config.Clean.CleanRecentDocs || config.Clean.CleanPrefetch ||
        config.Clean.CleanWindowsUpdate || config.Clean.CleanLogFiles || config.Clean.CleanFontCache ||
        config.Clean.CleanShaderCache || config.Clean.CleanIconCache || config.Clean.CleanInternetCache ||
        config.Clean.CleanOldWindows || config.Clean.CleanDnsCache || config.Clean.CleanClipboard;

    public override Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct) =>
        Task.Run(() => AnalyzeCore(ctx, ct), ct);

    private IReadOnlyList<CleanItem> AnalyzeCore(CleanContext ctx, CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var c = ctx.Config.Clean;
        var progress = ctx.Progress;
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        if (c.CleanTemp)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning user Temp...", IsIndeterminate = true });
            items.Add(MakeDirItem("User Temporary Files", "Files in %TEMP%", Path.GetTempPath(),
                requiresElevation: false, ct: ct, shallow: false, progress: progress));

            progress?.Report(new CleanProgress { Message = "Scanning Windows\\Temp...", IsIndeterminate = true });
            items.Add(MakeDirItem("Windows Temporary Files", "Files in Windows\\Temp",
                Path.Combine(windows, "Temp"),
                requiresElevation: true, ct: ct, shallow: true, progress: progress));
        }

        if (c.CleanRecycleBin)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Recycle Bin...", IsIndeterminate = true });
            var (size, count) = RecycleBinHelper.Query();
            items.Add(new CleanItem
            {
                ProviderId = Id,
                Category = Category,
                Name = "Recycle Bin",
                Description = $"{count} item(s)",
                Path = "",
                SizeBytes = size,
                Kind = CleanItemKind.RecycleBin,
                IsSelected = size > 0
            });
        }

        if (c.CleanThumbnails)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning thumbnail cache...", IsIndeterminate = true });
            var thumb = Path.Combine(local, "Microsoft", "Windows", "Explorer");
            items.Add(MakePatternItem("Thumbnail Cache", "Windows Explorer thumbnail database",
                thumb, "thumbcache_*.db"));
        }

        if (c.CleanIconCache)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning icon cache...", IsIndeterminate = true });
            var explorer = Path.Combine(local, "Microsoft", "Windows", "Explorer");
            items.Add(MakePatternItem("Icon Cache (Explorer)", "Explorer iconcache_*.db",
                explorer, "iconcache_*.db"));
            items.Add(MakeFileItem("IconCache.db", "Legacy Explorer icon cache",
                Path.Combine(local, "IconCache.db")));
        }

        if (c.CleanInternetCache)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Internet cache...", IsIndeterminate = true });
            items.Add(MakeDirItem("Temporary Internet Files", "Windows INetCache",
                Path.Combine(local, "Microsoft", "Windows", "INetCache"),
                false, ct, shallow: true, progress));
            items.Add(MakeDirItem("IE Content.IE5", "Legacy Internet Explorer cache",
                Path.Combine(local, "Microsoft", "Windows", "INetCache", "IE"),
                false, ct, shallow: true, progress));
        }

        if (c.CleanFontCache)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning font cache...", IsIndeterminate = true });
            items.Add(MakeDirItem("Font Cache", "Per-user font cache",
                Path.Combine(local, "Microsoft", "FontCache"),
                false, ct, shallow: true, progress));
            items.Add(MakeDirItem("System Font Cache", "LocalService FontCache",
                Path.Combine(windows, "ServiceProfiles", "LocalService", "AppData", "Local", "FontCache"),
                true, ct, shallow: true, progress));
            items.Add(MakeFileItem("FNTCACHE.DAT", "System font cache file",
                Path.Combine(windows, "System32", "FNTCACHE.DAT")));
        }

        if (c.CleanShaderCache)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning shader caches...", IsIndeterminate = true });
            items.Add(MakeDirItem("DirectX Shader Cache", "D3DSCache",
                Path.Combine(local, "D3DSCache"), false, ct, shallow: true, progress));
            items.Add(MakeDirItem("NVIDIA DX Cache", "NVIDIA DirectX shader cache",
                Path.Combine(local, "NVIDIA", "DXCache"), false, ct, shallow: true, progress));
            items.Add(MakeDirItem("NVIDIA GL Cache", "NVIDIA OpenGL shader cache",
                Path.Combine(local, "NVIDIA", "GLCache"), false, ct, shallow: true, progress));
            items.Add(MakeDirItem("AMD DX Cache", "AMD DirectX shader cache",
                Path.Combine(local, "AMD", "DxCache"), false, ct, shallow: true, progress));
            items.Add(MakeDirItem("AMD GL Cache", "AMD OpenGL shader cache",
                Path.Combine(local, "AMD", "GLCache"), false, ct, shallow: true, progress));
            items.Add(MakeDirItem("Intel Shader Cache", "Intel GPU shader cache",
                Path.Combine(local, "Intel", "ShaderCache"), false, ct, shallow: true, progress));
        }

        if (c.CleanDeliveryOptimization)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Delivery Optimization...", IsIndeterminate = true });
            items.Add(MakeDirItem("Delivery Optimization Cache", "Windows Update peer cache",
                Path.Combine(windows, "SoftwareDistribution", "DeliveryOptimization", "Cache"),
                true, ct, shallow: true, progress));
        }

        if (c.CleanWindowsUpdate)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Windows Update cache...", IsIndeterminate = true });
            items.Add(MakeDirItem("Windows Update Download Cache", "Downloaded update packages",
                Path.Combine(windows, "SoftwareDistribution", "Download"),
                true, ct, shallow: true, progress));
        }

        if (c.CleanErrorReports)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning error reports...", IsIndeterminate = true });
            items.Add(MakeDirItem("Windows Error Reports", "WER report archives",
                Path.Combine(programData, "Microsoft", "Windows", "WER"),
                true, ct, shallow: true, progress));
            items.Add(MakeDirItem("User Error Reports", "Per-user WER data",
                Path.Combine(local, "Microsoft", "Windows", "WER"),
                false, ct, shallow: true, progress));
            items.Add(MakeDirItem("Crash Dumps", "User-mode crash dumps",
                Path.Combine(local, "CrashDumps"),
                false, ct, shallow: true, progress));
        }

        if (c.CleanMemoryDumps)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning memory dumps...", IsIndeterminate = true });
            items.Add(MakeDirItem("Memory Dump Files", "Windows minidumps",
                Path.Combine(windows, "Minidump"),
                true, ct, shallow: true, progress));
            items.Add(MakeFileItem("MEMORY.DMP", "Full memory dump",
                Path.Combine(windows, "MEMORY.DMP")));
            items.Add(MakeDirItem("Live Kernel Reports", "LiveKernelReports",
                Path.Combine(windows, "LiveKernelReports"),
                true, ct, shallow: true, progress));
        }

        if (c.CleanLogFiles)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Windows log files...", IsIndeterminate = true });
            items.Add(MakeDirItem("Windows Logs", "Windows\\Logs",
                Path.Combine(windows, "Logs"), true, ct, shallow: true, progress));
            items.Add(MakePatternItem("CBS Logs", "Component Based Servicing logs",
                Path.Combine(windows, "Logs", "CBS"), "*.log", requiresElevation: true));
            items.Add(MakeDirItem("Setup Logs (Panther)", "Windows setup / upgrade logs",
                Path.Combine(windows, "Panther"), true, ct, shallow: true, progress));
            items.Add(MakePatternItem("Setup API Logs", "setupapi*.log",
                Path.Combine(windows, "INF"), "setupapi*.log", requiresElevation: true));
            items.Add(MakeDirItem("Windows Defender Scan History", "Defender scan logs (not quarantine)",
                Path.Combine(programData, "Microsoft", "Windows Defender", "Scans", "History"),
                true, ct, shallow: true, progress));
        }

        if (c.CleanRecentDocs)
        {
            ct.ThrowIfCancellationRequested();
            items.Add(MakeDirItem("Recent Documents", "Shortcuts to recently opened files",
                Environment.GetFolderPath(Environment.SpecialFolder.Recent),
                false, ct, shallow: true, progress));
        }

        if (c.CleanPrefetch)
        {
            ct.ThrowIfCancellationRequested();
            items.Add(MakeDirItem("Prefetch", "Application prefetch data (optional)",
                Path.Combine(windows, "Prefetch"),
                true, ct, shallow: true, progress));
        }

        if (c.CleanOldWindows)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new CleanProgress { Message = "Scanning Windows.old...", IsIndeterminate = true });
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
            {
                var old = Path.Combine(drive.RootDirectory.FullName, "Windows.old");
                items.Add(MakeDirItem(
                    $"Previous Windows installation ({drive.Name.TrimEnd('\\')})",
                    "Windows.old leftover from an upgrade",
                    old, true, ct, shallow: true, progress));
            }
        }

        if (c.CleanDnsCache)
            items.Add(MakeActionItem("DNS Cache", "Flush the DNS resolver cache (ipconfig /flushdns)", "flushdns"));

        if (c.CleanClipboard)
            items.Add(MakeActionItem("Clipboard", "Empty the Windows clipboard", "clipboard"));

        return items
            .Where(i =>
                i.Kind == CleanItemKind.RecycleBin ||
                i.Kind == CleanItemKind.Other ||
                i.SizeBytes > 0 ||
                i.Metadata.ContainsKey("exists") ||
                (!string.IsNullOrEmpty(i.Path) && (Directory.Exists(i.Path) || File.Exists(i.Path))))
            .Where(i => string.IsNullOrEmpty(i.Path) || !PathHelper.IsExcluded(i.Path, ctx.ExcludedPaths))
            .ToList();
    }
}
