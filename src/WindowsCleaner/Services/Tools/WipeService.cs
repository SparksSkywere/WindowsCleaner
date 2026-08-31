using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class WipeService
{
    private readonly LogService _log;

    public WipeService(LogService log) => _log = log;

    public async Task<long> WipeFreeSpaceAsync(
        string driveRoot,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var root = Path.GetPathRoot(driveRoot) ?? driveRoot;
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException(root);

        return await Task.Run(() =>
        {
            var wipeDir = Path.Combine(root, $"$WCWipe_{Guid.NewGuid():N}");
            Directory.CreateDirectory(wipeDir);
            long written = 0;
            const int bufferSize = 1024 * 1024;
            var buffer = new byte[bufferSize];
            new Random().NextBytes(buffer);

            try
            {
                var fileIndex = 0;
                while (!ct.IsCancellationRequested)
                {
                    var drive = new DriveInfo(root);
                    if (drive.AvailableFreeSpace < bufferSize * 2)
                        break;

                    var path = Path.Combine(wipeDir, $"wipe_{fileIndex++}.bin");
                    using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize))
                    {
                        // Write until low on space or ~256 MB per file
                        long fileWritten = 0;
                        while (fileWritten < 256L * 1024 * 1024)
                        {
                            ct.ThrowIfCancellationRequested();
                            drive = new DriveInfo(root);
                            if (drive.AvailableFreeSpace < bufferSize * 4)
                                break;

                            fs.Write(buffer, 0, buffer.Length);
                            fileWritten += buffer.Length;
                            written += buffer.Length;
                        }
                    }

                    progress?.Report(new CleanProgress
                    {
                        Message = $"Wiping free space... {FileSizeFormatter.Format(written)}",
                        IsIndeterminate = true
                    });
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(wipeDir))
                        Directory.Delete(wipeDir, recursive: true);
                }
                catch (Exception ex)
                {
                    _log.Warn($"Cleanup of wipe files: {ex.Message}");
                }
            }

            _log.Success($"Free space wipe complete on {root} ({FileSizeFormatter.Format(written)} written).");
            return written;
        }, ct).ConfigureAwait(false);
    }
}
