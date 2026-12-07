using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace DeviceDock.Services;

/// <summary>
/// Runs PowerShell, asking for administrator rights (UAC) when the action needs them.
/// DeviceDock itself always runs as a normal user.
/// </summary>
public static class Elevation
{
    private const int ErrorCancelled = 1223;

    public static bool IsAdministrator
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Runs a PowerShell script and returns its exit code.</summary>
    /// <exception cref="OperationCanceledException">The user said no at the UAC prompt.</exception>
    public static Task<int> RunPowerShellAsync(string script, bool elevated)
    {
        var encoded = Convert.ToBase64String(
            Encoding.Unicode.GetBytes("$ErrorActionPreference = 'Stop'\n" + script));
        var args = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}";

        var psi = new ProcessStartInfo("powershell.exe", args);
        if (elevated && !IsAdministrator)
        {
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;
        }
        else
        {
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
        }

        return Task.Run(() =>
        {
            try
            {
                using var process = Process.Start(psi)
                    ?? throw new InvalidOperationException("Could not start PowerShell.");
                process.WaitForExit();
                return process.ExitCode;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                throw new OperationCanceledException("Windows asked for permission and the answer was No, so nothing was changed.");
            }
        });
    }

    /// <summary>Quotes a value for use inside a PowerShell single-quoted string.</summary>
    public static string PsQuote(string value) => "'" + value.Replace("'", "''") + "'";
}
