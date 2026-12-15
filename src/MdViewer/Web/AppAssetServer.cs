using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;

namespace MdViewer.Web;

/// <summary>
/// Serve gli asset web incorporati nell'exe su https://app.mdviewer/ e i file locali del documento
/// (immagini ecc.) su https://doc-N.mdviewer/, con l'host mappato sulla radice del volume.
/// </summary>
internal sealed class AppAssetServer
{
    public const string Host = "app.mdviewer";
    public const string Origin = "https://" + Host + "/";
    public const string StartUrl = Origin + "viewer.html";

    private static readonly Assembly Asm = typeof(AppAssetServer).Assembly;

    // %(RecursiveDir) produce "web/vendor\x.js": si normalizzano i nomi con '/'
    private static readonly Dictionary<string, string> Resources = Asm.GetManifestResourceNames()
        .Where(n => n.StartsWith("web/", StringComparison.Ordinal))
        .ToDictionary(n => n.Replace('\\', '/'), n => n, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".txt"] = "text/plain; charset=utf-8",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".bmp"] = "image/bmp",
        [".ico"] = "image/x-icon",
        [".avif"] = "image/avif",
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
    };

    private readonly CoreWebView2 _core;
    private readonly CoreWebView2Environment _environment;
    private string? _docHost;
    private string? _docRoot;

    public AppAssetServer(CoreWebView2 core, CoreWebView2Environment environment)
    {
        _core = core;
        _environment = environment;
        core.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += OnWebResourceRequested;
    }

    /// <summary>Attiva un nuovo host per i file del documento (il precedente smette di rispondere).</summary>
    public void SetDocumentHost(string host, string root)
    {
        if (_docHost is not null)
            _core.RemoveWebResourceRequestedFilter($"https://{_docHost}/*", CoreWebView2WebResourceContext.All,
                CoreWebView2WebResourceRequestSourceKinds.All);
        _docHost = host;
        _docRoot = root;
        _core.AddWebResourceRequestedFilter($"https://{host}/*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri)) return;

        if (string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase))
            ServeAsset(e, uri);
        else if (_docHost is not null && string.Equals(uri.Host, _docHost, StringComparison.OrdinalIgnoreCase))
            ServeDocumentFile(e, uri);
    }

    private void ServeAsset(CoreWebView2WebResourceRequestedEventArgs e, Uri uri)
    {
        var relative = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        var stream = Resources.TryGetValue("web/" + relative, out var name) ? Asm.GetManifestResourceStream(name) : null;
        Respond(e, stream, Path.GetExtension(relative));
    }

    private void ServeDocumentFile(CoreWebView2WebResourceRequestedEventArgs e, Uri uri)
    {
        Stream? stream = null;
        string? path = null;
        if (e.Request.Method is "GET" or "HEAD")
        {
            try
            {
                path = DocumentLocation.ToLocalPath(_docRoot!, uri.AbsolutePath);
                if (File.Exists(path))
                    stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (Exception)
            {
                stream = null; // percorso non valido o file bloccato
            }
        }
        Respond(e, stream, path is null ? "" : Path.GetExtension(path));
    }

    private void Respond(CoreWebView2WebResourceRequestedEventArgs e, Stream? stream, string extension)
    {
        if (stream is null)
        {
            e.Response = _environment.CreateWebResourceResponse(null, 404, "Not Found", "Content-Type: text/plain");
            return;
        }
        var type = ContentTypes.GetValueOrDefault(extension, "application/octet-stream");
        e.Response = _environment.CreateWebResourceResponse(stream, 200, "OK",
            $"Content-Type: {type}\r\nCache-Control: no-cache\r\nX-Content-Type-Options: nosniff");
    }
}
