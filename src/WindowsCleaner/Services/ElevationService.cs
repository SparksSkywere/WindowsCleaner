using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace WindowsCleaner.Services;

public sealed class ElevationService
{
    private readonly LogService _log;

    public ElevationService(LogService log)
    {
        _log = log;
    }

    public bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public bool TryRelaunchElevated(string arguments = "")
    {
        try
        {
            var exe = Environment.ProcessPath ??
                       Path.Combine(AppContext.BaseDirectory, AppInfo.ExeFileName);

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(psi);
            _log.Info("Relaunched with elevated privileges.");
            return true;
        }
        catch (Exception ex)
        {
            _log.Warn($"Elevation cancelled or failed: {ex.Message}");
            return false;
        }
    }
}
