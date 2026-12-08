using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using DeviceFlow.Models;

namespace DeviceFlow.Services;

/// <summary>
/// Reads and controls installed printers through WMI (Win32_Printer).
/// Actions are tried as the normal user first; if Windows says "access denied",
/// they are retried with administrator rights (UAC prompt).
/// </summary>
public sealed class PrinterService
{
    private const uint AccessDenied = 5;
    private const int ExitPrinterNotFound = 3;

    // Win32_Printer.ExtendedPrinterStatus values
    private static readonly Dictionary<ushort, string> ExtendedStatus = new()
    {
        [3] = "Ready", [4] = "Printing", [5] = "Warming up", [6] = "Stopped",
        [7] = "Offline", [8] = "Paused", [9] = "Error", [10] = "Busy",
        [11] = "Not available", [12] = "Waiting", [13] = "Processing",
        [14] = "Initializing", [15] = "Power save", [16] = "Deleting job",
        [17] = "I/O active", [18] = "Manual feed",
    };

    public List<PrinterItem> GetPrinters()
    {
        var jobCounts = GetJobCounts();
        var printers = new List<PrinterItem>();

        using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Printer");
        foreach (ManagementObject p in searcher.Get())
        {
            using (p)
            {
                var name = p["Name"] as string;
                if (string.IsNullOrEmpty(name)) continue;

                var extended = Convert.ToUInt16(p["ExtendedPrinterStatus"] ?? (ushort)2);
                var printerState = Convert.ToUInt32(p["PrinterState"] ?? 0u);
                var printerStatus = Convert.ToUInt16(p["PrinterStatus"] ?? (ushort)2);

                printers.Add(new PrinterItem(name)
                {
                    IsDefault = p["Default"] is true,
                    IsNetwork = p["Network"] is true,
                    IsPaused = extended == 8 || (printerState & 1) != 0,
                    IsOffline = p["WorkOffline"] is true || extended == 7 || printerStatus == 7,
                    State = ExtendedStatus.TryGetValue(extended, out var text) ? text : "Ready",
                    JobCount = jobCounts.TryGetValue(name, out var jobs) ? jobs : 0,
                });
            }
        }

        return printers
            .OrderByDescending(p => p.IsDefault)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static Dictionary<string, int> GetJobCounts()
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_PrintJob");
            foreach (var job in searcher.Get())
            {
                using (job)
                {
                    // Job names look like "Printer name, 12"
                    if (job["Name"] is not string jobName) continue;
                    var comma = jobName.LastIndexOf(',');
                    if (comma <= 0) continue;
                    var printer = jobName[..comma];
                    counts[printer] = counts.TryGetValue(printer, out var n) ? n + 1 : 1;
                }
            }
        }
        catch (ManagementException) { }
        return counts;
    }

    public Task SetDefaultAsync(string name) => InvokeAsync(name, "SetDefaultPrinter");

    public Task PauseAsync(string name) => InvokeAsync(name, "Pause");

    public Task ResumeAsync(string name) => InvokeAsync(name, "Resume");

    public Task ClearQueueAsync(string name) => InvokeAsync(name, "CancelAllJobs");

    public Task PrintTestPageAsync(string name) => InvokeAsync(name, "PrintTestPage");

    public async Task RemoveAsync(string name)
    {
        var deniedAsUser = await Task.Run(() =>
        {
            using var printer = FindPrinter(name);
            try
            {
                printer.Delete();
                return false;
            }
            catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
            {
                return true;
            }
        });
        if (!deniedAsUser) return;

        var script = $@"
$n = {Elevation.PsQuote(name)}
$p = Get-Printer | Where-Object {{ $_.Name -eq $n }}
if (-not $p) {{ exit {ExitPrinterNotFound} }}
$p | Remove-Printer
exit 0
";
        await RunElevatedAsync(name, script);
    }

    public static void OpenQueue(string name) =>
        Process.Start(new ProcessStartInfo("rundll32.exe", $"printui.dll,PrintUIEntry /o /n \"{name}\"")
        {
            UseShellExecute = false,
        });

    private async Task InvokeAsync(string name, string method)
    {
        var code = await Task.Run(() =>
        {
            using var printer = FindPrinter(name);
            return Convert.ToUInt32(printer.InvokeMethod(method, null));
        });

        if (code == 0) return;
        if (code != AccessDenied) throw new InvalidOperationException(DescribeError(name, code));

        // Pausing a printer or clearing other people's jobs normally needs admin rights.
        var script = $@"
$n = {Elevation.PsQuote(name)}
$p = Get-CimInstance Win32_Printer | Where-Object {{ $_.Name -eq $n }}
if (-not $p) {{ exit {ExitPrinterNotFound} }}
$r = $p | Invoke-CimMethod -MethodName {method}
exit [int]$r.ReturnValue
";
        await RunElevatedAsync(name, script);
    }

    private static async Task RunElevatedAsync(string name, string script)
    {
        var exit = await Elevation.RunPowerShellAsync(script, elevated: true);
        if (exit == ExitPrinterNotFound) throw new InvalidOperationException($"{name} isn't installed any more.");
        if (exit != 0) throw new InvalidOperationException(DescribeError(name, (uint)exit));
    }

    private static ManagementObject FindPrinter(string name)
    {
        var escaped = name.Replace("\\", "\\\\").Replace("'", "\\'");
        using var searcher = new ManagementObjectSearcher($"SELECT * FROM Win32_Printer WHERE Name = '{escaped}'");
        var printer = searcher.Get().Cast<ManagementObject>().FirstOrDefault();
        return printer ?? throw new InvalidOperationException($"{name} isn't installed any more.");
    }

    private static string DescribeError(string name, uint code) =>
        $"Windows couldn't change {name}: {new Win32Exception((int)code).Message}";
}
