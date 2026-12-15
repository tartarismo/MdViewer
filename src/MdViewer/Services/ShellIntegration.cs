using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MdViewer.Services;

/// <summary>Associazione file: verifica "app predefinita" e apertura delle impostazioni di Windows.</summary>
internal static class ShellIntegration
{
    public const string ProgId = "MdViewer.Markdown";
    public const string RegisteredAppName = "MdViewer";

    /// <summary>True se l'MSI ha registrato il ProgID (in sviluppo non c'è).</summary>
    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ProgId);
        return key is not null;
    }

    /// <summary>True se l'utente ha scelto MdViewer per i file .md.</summary>
    public static bool IsDefaultForMarkdown()
    {
        const string baseKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\";
        foreach (var sub in new[] { "UserChoiceLatest", "UserChoice" })
        {
            using var key = Registry.CurrentUser.OpenSubKey(baseKey + sub);
            if (key?.GetValue("ProgId") is string progId && !string.IsNullOrEmpty(progId))
                return progId.Equals(ProgId, StringComparison.OrdinalIgnoreCase) ||
                       progId.EndsWith(@"\MdViewer.exe", StringComparison.OrdinalIgnoreCase) ||
                       progId.Equals("MdViewer.exe", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public static void OpenDefaultAppsSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo($"ms-settings:defaultapps?registeredAppUser={RegisteredAppName}") { UseShellExecute = true });
        }
        catch
        {
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true });
        }
    }

    /// <summary>Avvisa Explorer che le associazioni sono cambiate (icone, "Apri con").</summary>
    public static void NotifyAssociationsChanged() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
