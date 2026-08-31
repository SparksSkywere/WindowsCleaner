using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class PerformanceService
{
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "smss", "csrss", "wininit", "winlogon", "services", "lsass",
        "svchost", "Memory Compression", "Registry", "dwm", "fontdrvhost"
    };

    private readonly LogService _log;

    public PerformanceService(LogService log) => _log = log;

    public Task<IReadOnlyList<ProcessInfoItem>> GetProcessesAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var list = new List<ProcessInfoItem>();
            foreach (var proc in Process.GetProcesses())
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    using (proc)
                    {
                        if (proc.Id <= 4) continue;
                        string path = "";
                        try { path = proc.MainModule?.FileName ?? ""; } catch { /* access denied */ }

                        list.Add(new ProcessInfoItem
                        {
                            ProcessId = proc.Id,
                            Name = proc.ProcessName,
                            Path = path,
                            WorkingSetMb = proc.WorkingSet64 / (1024.0 * 1024.0)
                        });
                    }
                }
                catch
                {
                    // skip
                }
            }

            return (IReadOnlyList<ProcessInfoItem>)list
                .OrderByDescending(p => p.WorkingSetMb)
                .Take(100)
                .ToList();
        }, ct);

    public bool SuspendProcess(int pid)
    {
        if (!CanModify(pid, out var name))
            return false;

        try
        {
            var handle = OpenProcess(0x0800 /* PROCESS_SUSPEND_RESUME */, false, pid);
            if (handle == IntPtr.Zero)
            {
                _log.Warn($"Cannot open process {pid} ({name}) for suspend.");
                return false;
            }

            try
            {
                var status = NtSuspendProcess(handle);
                if (status == 0)
                {
                    _log.Info($"Suspended process {name} ({pid}).");
                    return true;
                }

                _log.Warn($"NtSuspendProcess failed: 0x{status:X}");
                return false;
            }
            finally
            {
                CloseHandle(handle);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Suspend failed: {ex.Message}");
            return false;
        }
    }

    public bool ResumeProcess(int pid)
    {
        if (!CanModify(pid, out var name))
            return false;

        try
        {
            var handle = OpenProcess(0x0800, false, pid);
            if (handle == IntPtr.Zero) return false;

            try
            {
                var status = NtResumeProcess(handle);
                if (status == 0)
                {
                    _log.Info($"Resumed process {name} ({pid}).");
                    return true;
                }

                return false;
            }
            finally
            {
                CloseHandle(handle);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Resume failed: {ex.Message}");
            return false;
        }
    }

    private bool CanModify(int pid, out string name)
    {
        name = "";
        if (pid <= 4)
        {
            _log.Warn("Refusing to modify system process.");
            return false;
        }

        try
        {
            using var proc = Process.GetProcessById(pid);
            name = proc.ProcessName;
            if (ProtectedNames.Contains(name))
            {
                _log.Warn($"Refusing to modify protected process: {name}");
                return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr processHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(IntPtr processHandle);
}
