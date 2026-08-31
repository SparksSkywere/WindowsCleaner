using WindowsCleaner.Helpers;
using WindowsCleaner.Services;

namespace WindowsCleaner.Cli;

public static class CliHost
{
    public static bool ShouldRunCli(string[] args)
    {
        if (args.Length == 0) return false;

        var set = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
        return set.Contains("--no-ui") ||
               set.Contains("--clean") ||
               set.Contains("--analyze") ||
               set.Contains("--schedule-create") ||
               set.Contains("--schedule-remove") ||
               set.Contains("--help") ||
               set.Contains("-h") ||
               set.Contains("/?");
    }

    public static async Task<int> RunAsync(
        string[] args,
        CleanerService cleaner,
        SchedulerService scheduler,
        LogService log)
    {
        var set = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);

        if (set.Contains("--help") || set.Contains("-h") || set.Contains("/?"))
        {
            PrintHelp();
            return 0;
        }

        try
        {
            if (set.Contains("--schedule-create"))
            {
                var hour = 10;
                var minute = 0;
                for (var i = 0; i < args.Length - 1; i++)
                {
                    if (args[i].Equals("--at", StringComparison.OrdinalIgnoreCase) &&
                        TimeSpan.TryParse(args[i + 1], out var ts))
                    {
                        hour = ts.Hours;
                        minute = ts.Minutes;
                    }
                }

                return scheduler.CreateDailyTask(new TimeSpan(hour, minute, 0)) ? 0 : 1;
            }

            if (set.Contains("--schedule-remove"))
                return scheduler.RemoveTask() ? 0 : 1;

            if (set.Contains("--analyze") || set.Contains("--clean"))
            {
                Console.WriteLine("Analyzing...");
                var items = await cleaner.AnalyzeAsync(null, null, CancellationToken.None).ConfigureAwait(false);
                var total = items.Sum(i => i.SizeBytes);
                Console.WriteLine($"Found {items.Count} item(s), {FileSizeFormatter.Format(total)}.");

                if (set.Contains("--analyze") && !set.Contains("--clean"))
                {
                    foreach (var item in items)
                        Console.WriteLine($"  [{item.Category}] {item.Name}: {FileSizeFormatter.Format(item.SizeBytes)}");
                    return 0;
                }

                if (set.Contains("--clean"))
                {
                    foreach (var item in items)
                        item.IsSelected = true;

                    Console.WriteLine("Cleaning...");
                    var result = await cleaner.CleanAsync(items, null, CancellationToken.None).ConfigureAwait(false);
                    Console.WriteLine($"Done. Freed {FileSizeFormatter.Format(result.BytesFreed)} " +
                                      $"({result.ItemsSucceeded} ok, {result.ItemsFailed} failed).");
                    foreach (var err in result.Errors.Take(20))
                        Console.WriteLine($"  ERR {err}");
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            log.Error(ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"""
            {AppInfo.ProductName} CLI

              --analyze              Scan and list reclaimable items
              --clean                Analyze and clean enabled categories
              --no-ui                Run without showing the window
              --schedule-create      Create daily cleanup task
              --schedule-remove      Remove scheduled task
              --at HH:mm             Time for schedule-create (default 10:00)
              --help                 Show this help
            """);
    }
}
