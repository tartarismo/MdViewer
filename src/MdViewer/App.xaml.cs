using System.IO;
using System.Windows;
using System.Windows.Threading;
using MdViewer.Services;

namespace MdViewer;

public partial class App : Application
{
    /// <summary>
    /// Esportazione da riga di comando: MdViewer.exe --export-pdf in.md out.pdf
    /// oppure (verifica UI) MdViewer.exe --screenshot in.md out.png [light|dark]
    /// </summary>
    internal sealed record ExportRequest(string Input, string Output, bool Screenshot = false, string? Theme = null);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;

        var args = e.Args;
        ExportRequest? export = null;
        string? file = null;

        var isPdf = args.Length >= 1 && args[0].Equals("--export-pdf", StringComparison.OrdinalIgnoreCase);
        var isShot = args.Length >= 1 && args[0].Equals("--screenshot", StringComparison.OrdinalIgnoreCase);
        if (isPdf || isShot)
        {
            if (args.Length < 3)
            {
                Shutdown(2);
                return;
            }
            export = new ExportRequest(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), isShot,
                args.Length >= 4 ? args[3] : null);
        }
        else
        {
            file = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
            if (file is not null) file = Path.GetFullPath(file);
        }

        var settings = AppSettings.Load();
        if (export?.Theme is { } theme) settings.Theme = theme;
        if (export is not null) settings.Zoom = 1.0;
        var window = new MainWindow(file ?? export?.Input, settings, export);
        window.Show();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (MainWindow is MainWindow { IsExportMode: true })
        {
            Shutdown(3);
            return;
        }
        MessageBox.Show(e.Exception.Message, AppSettings.Load().Text("MdViewer – errore", "MdViewer – error"), MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
