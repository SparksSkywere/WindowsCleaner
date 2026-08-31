using System.Management;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class RestorePointService
{
    private readonly LogService _log;
    private readonly ElevationService _elevation;

    public RestorePointService(LogService log, ElevationService elevation)
    {
        _log = log;
        _elevation = elevation;
    }

    public Task<IReadOnlyList<RestorePointInfo>> GetRestorePointsAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var list = new List<RestorePointInfo>();
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\default", "SELECT * FROM SystemRestore");
                foreach (ManagementObject obj in searcher.Get())
                {
                    ct.ThrowIfCancellationRequested();
                    var seq = Convert.ToUInt32(obj["SequenceNumber"] ?? 0);
                    var desc = obj["Description"]?.ToString() ?? "";
                    var creation = ParseWmiDate(obj["CreationTime"]?.ToString());
                    var type = obj["RestorePointType"]?.ToString() ?? "";

                    list.Add(new RestorePointInfo
                    {
                        SequenceNumber = seq,
                        Description = desc,
                        CreationTime = creation,
                        Type = type
                    });
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Could not list restore points: {ex.Message}");
            }

            return (IReadOnlyList<RestorePointInfo>)list.OrderByDescending(r => r.CreationTime).ToList();
        }, ct);

    public Task<bool> CreateAsync(string description, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            if (!_elevation.IsElevated)
            {
                _log.Warn("Creating restore points requires administrator rights.");
                return false;
            }

            try
            {
                using var sys = new ManagementClass(@"root\default", "SystemRestore", null);
                var inParams = sys.GetMethodParameters("CreateRestorePoint");
                inParams["Description"] = string.IsNullOrWhiteSpace(description)
                    ? $"{AppInfo.ProductName} checkpoint"
                    : description;
                inParams["RestorePointType"] = 0; // APPLICATION_INSTALL
                inParams["EventType"] = 100; // BEGIN_SYSTEM_CHANGE

                var result = sys.InvokeMethod("CreateRestorePoint", inParams, null);
                var code = Convert.ToInt32(result?["ReturnValue"] ?? -1);
                if (code == 0)
                {
                    _log.Success("Restore point created.");
                    return true;
                }

                _log.Error($"CreateRestorePoint returned {code}");
                return false;
            }
            catch (Exception ex)
            {
                _log.Error($"Create restore point failed: {ex.Message}");
                return false;
            }
        }, ct);

    private static DateTime ParseWmiDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < 14)
            return DateTime.MinValue;

        try
        {
            return new DateTime(
                int.Parse(value[..4]),
                int.Parse(value[4..6]),
                int.Parse(value[6..8]),
                int.Parse(value[8..10]),
                int.Parse(value[10..12]),
                int.Parse(value[12..14]));
        }
        catch
        {
            return DateTime.MinValue;
        }
    }
}
