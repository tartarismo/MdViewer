using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using MdViewer.Rendering;
using MdViewer.Services;
using MdViewer.Web;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace MdViewer;

public partial class MainWindow : Window
{
    private static readonly double[] ZoomSteps = [0.5, 0.67, 0.75, 0.8, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0];

    private static readonly HashSet<string> ShellSafeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".svg", ".pdf", ".txt", ".log", ".csv",
        ".docx", ".doc", ".xlsx", ".xls", ".pptx", ".ppt", ".json", ".xml",
    };

    private static readonly HashSet<string> AllowedContextMenuItems = new(StringComparer.OrdinalIgnoreCase)
    {
        "copy", "selectAll", "copyLinkLocation", "copyLinkToClipboard", "copyImage", "copyImageLocation",
    };

    private readonly AppSettings _settings;
    private readonly App.ExportRequest? _export;
    private readonly Stack<string> _history = new();
    private readonly System.Windows.Threading.DispatcherTimer _exportTimeout;

    private CoreWebView2? _core;
    private AppAssetServer? _assets;
    private string? _currentPath;
    private string? _docHost;
    private string? _docRoot;
    private int _hostCounter;
    private DocumentWatcher? _watcher;
    private bool _pageReady;
    private int _loadSeq;

    internal bool IsExportMode => _export is not null;

    internal MainWindow(string? path, AppSettings settings, App.ExportRequest? export = null)
    {
        InitializeComponent();
        _settings = settings;
        _export = export;
        _currentPath = path;
        _exportTimeout = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(90) };
        _exportTimeout.Tick += (_, _) => Application.Current.Shutdown(4);

        if (IsExportMode)
        {
            // Finestra fuori schermo: WebView2 ha bisogno di un HWND visibile per renderizzare
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -32000; Top = -32000; Width = 1100; Height = 900;
            ShowInTaskbar = false; ShowActivated = false; WindowStyle = WindowStyle.None;
        }
        else
        {
            RestorePlacement();
        }

        Loaded += async (_, _) => await InitializeWebViewAsync();
        Closing += (_, _) => SavePlacement();
        Closed += (_, _) => _watcher?.Dispose();
        Activated += (_, _) => { if (_pageReady) { _settings.Language = AppSettings.Load().Language; SendState(); } };
    }

    // ---------------------------------------------------------------- WebView2

    private async Task InitializeWebViewAsync()
    {
        CoreWebView2Environment environment;
        try
        {
            var userData = Path.Combine(AppSettings.DataFolder, "WebView2");
            environment = await CoreWebView2Environment.CreateAsync(null, userData);
            await Web.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            if (IsExportMode) { Application.Current.Shutdown(5); return; }
            MessageBox.Show(this,
                _settings.Text("Microsoft Edge WebView2 Runtime non è installato.\nScaricalo da https://go.microsoft.com/fwlink/p/?LinkId=2124703", "Microsoft Edge WebView2 Runtime is not installed.\nDownload it from https://go.microsoft.com/fwlink/p/?LinkId=2124703"),
                "MdViewer", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        _core = Web.CoreWebView2;
        var s = _core.Settings;
#if DEBUG
        s.AreDevToolsEnabled = true;
#else
        s.AreDevToolsEnabled = false;
#endif
        s.AreDefaultScriptDialogsEnabled = false;
        s.AreHostObjectsAllowed = false;
        s.IsStatusBarEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.IsWebMessageEnabled = true;
        s.IsZoomControlEnabled = true;
        s.IsSwipeNavigationEnabled = false;
        // Tutte le scorciatoie passano da viewer.js: niente stampa/ricerca/ricarica native del browser,
        // che salterebbero la preparazione (tema chiaro in stampa) o perderebbero il focus.
        // Copia, Seleziona tutto e Ctrl+rotellina restano attivi.
        s.AreBrowserAcceleratorKeysEnabled = false;

        _assets = new AppAssetServer(_core, environment);
        _core.NavigationStarting += OnNavigationStarting;
        _core.NewWindowRequested += (_, e) => e.Handled = true;
        _core.DownloadStarting += (_, e) => e.Cancel = true;
        _core.ContextMenuRequested += OnContextMenuRequested;
        _core.WebMessageReceived += OnWebMessageReceived;
        _core.ProcessFailed += (_, e) =>
        {
            if (IsExportMode) Application.Current.Shutdown(6);
        };

        Web.ZoomFactor = Math.Clamp(_settings.Zoom, ZoomSteps[0], ZoomSteps[^1]);
        // Ctrl+rotellina (lo zoom impostato da codice è gestito in ChangeZoom)
        Web.ZoomFactorChanged += (_, _) => OnZoomChanged();

        if (!IsExportMode && ShellIntegration.IsRegistered() && !_settings.ShellNotified)
        {
            ShellIntegration.NotifyAssociationsChanged();
            _settings.ShellNotified = true;
            _settings.Save();
        }

        await EnableDiagnosticLogAsync();

        if (IsExportMode) _exportTimeout.Start();
        _core.Navigate(AppAssetServer.StartUrl);
    }

    /// <summary>Diagnostica: con MDVIEWER_LOG=percorso scrive console ed errori della pagina su file.</summary>
    private async Task EnableDiagnosticLogAsync()
    {
        var logPath = Environment.GetEnvironmentVariable("MDVIEWER_LOG");
        if (string.IsNullOrWhiteSpace(logPath) || _core is null) return;
        var gate = new object();
        void Write(string kind, string json)
        {
            lock (gate) File.AppendAllText(logPath, $"{DateTime.Now:HH:mm:ss.fff} {kind} {json}{Environment.NewLine}");
        }
        foreach (var evt in new[] { "Runtime.consoleAPICalled", "Runtime.exceptionThrown", "Log.entryAdded" })
        {
            var name = evt;
            _core.GetDevToolsProtocolEventReceiver(name).DevToolsProtocolEventReceived += (_, e) => Write(name, e.ParameterObjectAsJson);
        }
        await _core.CallDevToolsProtocolMethodAsync("Runtime.enable", "{}");
        await _core.CallDevToolsProtocolMethodAsync("Log.enable", "{}");
        Write("start", "{}");
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (e.Uri.StartsWith(AppAssetServer.StartUrl, StringComparison.OrdinalIgnoreCase))
            return;

        e.Cancel = true;

        // File trascinato sulla finestra: Chromium prova a navigare a file:///…
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && uri.IsFile)
            Dispatcher.InvokeAsync(() => OpenFromUser(uri.LocalPath));
    }

    private void OnContextMenuRequested(object? sender, CoreWebView2ContextMenuRequestedEventArgs e)
    {
        var items = e.MenuItems;
        for (var i = items.Count - 1; i >= 0; i--)
        {
            if (items[i].Kind == CoreWebView2ContextMenuItemKind.Separator) continue;
            if (!AllowedContextMenuItems.Contains(items[i].Name)) items.RemoveAt(i);
        }
        // Via i separatori in testa, in coda o doppi
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var isSep = items[i].Kind == CoreWebView2ContextMenuItemKind.Separator;
            if (isSep && (i == 0 || i == items.Count - 1 || items[i - 1].Kind == CoreWebView2ContextMenuItemKind.Separator))
                items.RemoveAt(i);
        }
        if (items.Count == 0) e.Handled = true;
    }

    // ---------------------------------------------------------------- Messaggi dalla pagina

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            string? Str(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            switch (type)
            {
                case "ready":
                    _pageReady = true;
                    // Senza focus esplicito la tastiera resta sulla cornice WPF: Ctrl+F, PagGiù ecc.
                    // funzionerebbero solo dopo un clic nel documento
                    if (!IsExportMode) Web.Focus();
                    SendState();
                    if (_currentPath is not null) await LoadDocumentAsync(_currentPath, keepScroll: false);
                    else Post(new { type = "empty" });
                    break;

                case "rendered":
                    if (IsExportMode) await ExportAndExitAsync();
                    break;

                case "open": ShowOpenDialog(); break;
                case "reload": if (_currentPath is not null) await LoadDocumentAsync(_currentPath, keepScroll: true); break;
                case "back": await GoBackAsync(); break;
                case "close": Close(); break;
                case "zoom": ChangeZoom(root.GetProperty("delta").GetInt32()); break;
                case "print": if (_currentPath is not null) Post(new { type = "preparePrint", kind = "print" }); break;
                case "exportPdf": RequestPdfExport(); break;
                case "printReady": await OnPrintReadyAsync(Str("kind")); break;

                case "external": OpenExternal(Str("href")); break;
                case "openLocal": await OpenLocalLinkAsync(Str("path"), Str("hash")); break;

                case "dropFile":
                    if (e.AdditionalObjects?.Count > 0 && e.AdditionalObjects[0] is CoreWebView2File f)
                        OpenFromUser(f.Path);
                    break;

                case "setLanguage":
                    if (Str("language") is string language && language is "it" or "en" or "system")
                    {
                        _settings.Language = language;
                        _settings.Save(languageChanged: true);
                        SendState();
                    }
                    break;
                case "setTheme":
                    _settings.Theme = Str("theme") ?? "system";
                    _settings.Save();
                    break;
                case "setToc":
                    _settings.TocVisible = root.GetProperty("visible").GetBoolean();
                    _settings.Save();
                    break;
                case "setDefault":
                    ShellIntegration.OpenDefaultAppsSettings();
                    break;
                case "dismissBanner":
                    _settings.DefaultBannerDismissed = true;
                    _settings.Save();
                    break;
                case "openFolder":
                    if (_currentPath is not null)
                        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_currentPath}\"") { UseShellExecute = true });
                    break;
                case "about":
                    var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
                    Notice(_settings.Text($"MdViewer {version} — lettore Markdown in sola lettura con diagrammi Mermaid. ", $"MdViewer {version} — read-only Markdown viewer with Mermaid diagrams. ") +
                           _settings.Text("Componenti: Markdig, Mermaid, highlight.js, Microsoft Edge WebView2.", "Components: Markdig, Mermaid, highlight.js, Microsoft Edge WebView2."));
                    break;
            }
        }
        catch (Exception ex)
        {
            if (IsExportMode) { Application.Current.Shutdown(3); return; }
            Notice(_settings.Text("Errore: ", "Error: ") + ex.Message);
        }
    }

    private void Post(object message)
    {
        if (_core is null) return;
        _core.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }

    private void Notice(string text) => Post(new { type = "notice", text });

    private void SendState()
    {
        if (!_pageReady) return;
        var banner = !IsExportMode && !_settings.DefaultBannerDismissed &&
                     ShellIntegration.IsRegistered() && !ShellIntegration.IsDefaultForMarkdown();
        Post(new
        {
            type = "state",
            language = _settings.Language,
            uiLanguage = _settings.UiLanguage,
            theme = _settings.Theme,
            toc = _settings.TocVisible,
            banner,
            canGoBack = _history.Count > 0,
            zoom = Web.ZoomFactor,
        });
    }

    // ---------------------------------------------------------------- Documento

    private async Task LoadDocumentAsync(string path, bool keepScroll, string? anchor = null)
    {
        var seq = ++_loadSeq;
        var fullPath = Path.GetFullPath(path);

        if (!File.Exists(fullPath))
        {
            if (IsExportMode) { Application.Current.Shutdown(7); return; }
            if (keepScroll && _currentPath == fullPath)
            {
                Notice(_settings.Text("Il file è stato eliminato, rinominato o spostato. Viene mostrata l'ultima versione letta.", "The file was deleted, renamed or moved. Showing the last loaded version."));
                return;
            }
            Notice(_settings.Text($"File non trovato: {fullPath}", $"File not found: {fullPath}"));
            return;
        }

        string html;
        try
        {
            html = await Task.Run(() => MarkdownRenderer.ToHtml(ReadWithRetry(fullPath)));
        }
        catch (Exception ex)
        {
            Notice(_settings.Text($"Impossibile leggere il file: {ex.Message}", $"Could not read the file: {ex.Message}"));
            return;
        }
        if (seq != _loadSeq) return;

        var switched = !string.Equals(_currentPath, fullPath, StringComparison.OrdinalIgnoreCase) || _docHost is null;
        _currentPath = fullPath;
        if (switched) MapDocumentHost(fullPath);

        Title = $"{Path.GetFileName(fullPath)} — MdViewer";
        Post(new
        {
            type = "render",
            html,
            @base = DocumentLocation.GetBaseUrl(_docHost!, fullPath),
            fileName = Path.GetFileName(fullPath),
            filePath = fullPath,
            keepScroll = keepScroll && !switched,
            anchor,
        });

        if (switched && !IsExportMode)
        {
            _watcher?.Dispose();
            _watcher = new DocumentWatcher(fullPath, () =>
                Dispatcher.InvokeAsync(async () =>
                {
                    if (_currentPath is not null) await LoadDocumentAsync(_currentPath, keepScroll: true);
                }));
        }
        SendState();
    }

    private static string ReadWithRetry(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return MarkdownRenderer.ReadText(path);
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(120); // l'editor sta ancora scrivendo
            }
        }
    }

    /// <summary>Un host nuovo per ogni documento aperto: evita immagini in cache di altre cartelle.</summary>
    private void MapDocumentHost(string fullPath)
    {
        if (_assets is null) return;
        _docHost = $"doc-{++_hostCounter}.mdviewer";
        _docRoot = DocumentLocation.GetRoot(fullPath);
        _assets.SetDocumentHost(_docHost, _docRoot);
    }

    private async void OpenFromUser(string path)
    {
        if (!File.Exists(path)) return;
        if (!DocumentLocation.IsMarkdown(path) && !path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
        {
            Notice(_settings.Text($"Non è un file Markdown: {Path.GetFileName(path)}", $"Not a Markdown file: {Path.GetFileName(path)}"));
            return;
        }
        await NavigateToAsync(path, anchor: null);
    }

    private async Task NavigateToAsync(string path, string? anchor)
    {
        if (_currentPath is not null && !string.Equals(_currentPath, path, StringComparison.OrdinalIgnoreCase))
            _history.Push(_currentPath);
        await LoadDocumentAsync(path, keepScroll: false, anchor);
    }

    private async Task GoBackAsync()
    {
        while (_history.Count > 0)
        {
            var previous = _history.Pop();
            if (File.Exists(previous))
            {
                await LoadDocumentAsync(previous, keepScroll: false);
                return;
            }
        }
        SendState();
    }

    private void ShowOpenDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = _settings.Text("Apri file Markdown", "Open Markdown file"),
            Filter = _settings.Text("File Markdown (*.md;*.markdown;*.mdown;*.mkd)|*.md;*.markdown;*.mdown;*.mkd;*.mkdn;*.mdwn|File di testo (*.txt)|*.txt|Tutti i file (*.*)|*.*", "Markdown files (*.md;*.markdown;*.mdown;*.mkd)|*.md;*.markdown;*.mdown;*.mkd;*.mkdn;*.mdwn|Text files (*.txt)|*.txt|All files (*.*)|*.*"),
            InitialDirectory = _currentPath is not null ? Path.GetDirectoryName(_currentPath) : null,
        };
        if (dialog.ShowDialog(this) == true) OpenFromUser(dialog.FileName);
    }

    // ---------------------------------------------------------------- Link

    private void OpenExternal(string? href)
    {
        if (href is null || !Uri.TryCreate(href, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme is not ("http" or "https" or "mailto")) return;
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private async Task OpenLocalLinkAsync(string? urlPath, string? hash)
    {
        if (urlPath is null || _docRoot is null) return;
        string target;
        try
        {
            target = DocumentLocation.ToLocalPath(_docRoot, urlPath);
        }
        catch (Exception)
        {
            return;
        }

        var anchor = string.IsNullOrEmpty(hash) ? null : Uri.UnescapeDataString(hash.TrimStart('#'));

        if (string.Equals(target, _currentPath, StringComparison.OrdinalIgnoreCase))
        {
            if (anchor is not null) Post(new { type = "scrollTo", anchor });
            return;
        }
        if (Directory.Exists(target))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = true });
            return;
        }
        if (!File.Exists(target))
        {
            Notice(_settings.Text($"Link non valido, file non trovato: {target}", $"Broken link, file not found: {target}"));
            return;
        }
        if (DocumentLocation.IsMarkdown(target))
        {
            await NavigateToAsync(target, anchor);
            return;
        }
        if (ShellSafeExtensions.Contains(Path.GetExtension(target)))
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        else
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
    }

    // ---------------------------------------------------------------- Zoom

    private void ChangeZoom(int delta)
    {
        var current = Web.ZoomFactor;
        double next;
        if (delta == 0) next = 1.0;
        else if (delta > 0) next = ZoomSteps.FirstOrDefault(z => z > current + 0.001, ZoomSteps[^1]);
        else next = ZoomSteps.LastOrDefault(z => z < current - 0.001, ZoomSteps[0]);
        Web.ZoomFactor = next;
        OnZoomChanged(); // impostato da codice: ZoomFactorChanged non sempre scatta
    }

    private void OnZoomChanged()
    {
        _settings.Zoom = Web.ZoomFactor;
        SendState();
    }

    // ---------------------------------------------------------------- Stampa / PDF

    private string? _pendingPdfPath;

    private void RequestPdfExport()
    {
        if (_currentPath is null) return;
        var dialog = new SaveFileDialog
        {
            Title = _settings.Text("Esporta PDF", "Export PDF"),
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = Path.GetFileNameWithoutExtension(_currentPath) + ".pdf",
            InitialDirectory = Path.GetDirectoryName(_currentPath),
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != true) return;
        _pendingPdfPath = dialog.FileName;
        Post(new { type = "preparePrint", kind = "pdf" });
    }

    private async Task OnPrintReadyAsync(string? kind)
    {
        if (_core is null) return;
        if (kind == "cli")
        {
            await WriteCliPdfAsync();
            return;
        }
        if (kind == "print")
        {
            _core.ShowPrintUI(CoreWebView2PrintDialogKind.Browser);
            return;
        }

        if (kind == "pdf" && _pendingPdfPath is not null)
        {
            var target = _pendingPdfPath;
            _pendingPdfPath = null;
            var ok = await _core.PrintToPdfAsync(target, CreatePdfSettings());
            Post(new { type = "endPrint" });
            Notice(ok ? _settings.Text($"PDF esportato: {target}", $"PDF exported: {target}") : _settings.Text("Esportazione PDF non riuscita.", "PDF export failed."));
        }
    }

    private CoreWebView2PrintSettings CreatePdfSettings()
    {
        var settings = _core!.Environment.CreatePrintSettings();
        settings.ShouldPrintBackgrounds = true;
        settings.ShouldPrintHeaderAndFooter = true;
        settings.HeaderTitle = Path.GetFileName(_currentPath ?? "");
        settings.FooterUri = _currentPath ?? "";
        settings.MarginTop = settings.MarginBottom = 0.4;
        settings.MarginLeft = settings.MarginRight = 0.4;
        return settings;
    }

    private bool _exportStarted;

    /// <summary>Documento renderizzato in modalità CLI: forza il tema chiaro, poi stampa (vedi OnPrintReadyAsync).</summary>
    private Task ExportAndExitAsync()
    {
        if (_export is null || _exportStarted) return Task.CompletedTask;
        _exportStarted = true;
        if (_export.Screenshot) return CaptureScreenshotAsync();
        Post(new { type = "preparePrint", kind = "cli" });
        return Task.CompletedTask;
    }

    private async Task CaptureScreenshotAsync()
    {
        if (_export is null || _core is null) return;
        await Task.Delay(800); // lascia completare layout e font
        Directory.CreateDirectory(Path.GetDirectoryName(_export.Output)!);
        await using (var file = File.Create(_export.Output))
            await _core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
        _exportTimeout.Stop();
        Application.Current.Shutdown(0);
    }

    private async Task WriteCliPdfAsync()
    {
        if (_export is null || _core is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_export.Output)!);
        var ok = await _core.PrintToPdfAsync(_export.Output, CreatePdfSettings());
        _exportTimeout.Stop();
        Application.Current.Shutdown(ok ? 0 : 1);
    }

    // ---------------------------------------------------------------- Posizione finestra

    private void RestorePlacement()
    {
        Width = Math.Max(MinWidth, _settings.Width);
        Height = Math.Max(MinHeight, _settings.Height);
        if (_settings.Left is double left && _settings.Top is double top &&
            left >= SystemParameters.VirtualScreenLeft &&
            top >= SystemParameters.VirtualScreenTop &&
            left + 100 <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth &&
            top + 100 <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            // Finestre successive leggermente sfalsate
            var offset = Process.GetProcessesByName("MdViewer").Length > 1 ? 28 : 0;
            Left = left + offset;
            Top = top + offset;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        if (_settings.Maximized) WindowState = WindowState.Maximized;
    }

    private void SavePlacement()
    {
        if (IsExportMode) return;
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (!bounds.IsEmpty)
        {
            _settings.Left = bounds.Left;
            _settings.Top = bounds.Top;
            _settings.Width = bounds.Width;
            _settings.Height = bounds.Height;
        }
        _settings.Maximized = WindowState == WindowState.Maximized;
        _settings.Save();
    }
}
