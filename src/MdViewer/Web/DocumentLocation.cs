using System.IO;

namespace MdViewer.Web;

/// <summary>
/// Converte tra percorsi su disco e URL del virtual host del documento.
/// L'host è mappato sulla radice del volume (C:\ o \\server\share), così i link relativi
/// con "../" e le immagini in cartelle superiori funzionano.
/// </summary>
internal static class DocumentLocation
{
    public static string GetRoot(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath) ?? throw new ArgumentException("Percorso senza radice", nameof(fullPath));
        return root.EndsWith('\\') ? root : root + "\\";
    }

    /// <summary>URL base (cartella del documento, con '/' finale) per &lt;base href&gt;.</summary>
    public static string GetBaseUrl(string host, string documentPath)
    {
        var full = Path.GetFullPath(documentPath);
        var root = GetRoot(full);
        var folder = Path.GetDirectoryName(full)!;
        var relative = folder.Length > root.Length ? folder[root.Length..] : string.Empty;
        var segments = relative.Split('\\', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString);
        var path = string.Join('/', segments);
        return $"https://{host}/" + (path.Length > 0 ? path + "/" : string.Empty);
    }

    /// <summary>Da pathname URL (percent-encoded, relativo alla radice) a percorso su disco.</summary>
    public static string ToLocalPath(string root, string urlPathname)
    {
        var decoded = Uri.UnescapeDataString(urlPathname).TrimStart('/').Replace('/', '\\');
        var full = Path.GetFullPath(Path.Combine(root, decoded));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Percorso fuori dal volume del documento");
        return full;
    }

    public static bool IsMarkdown(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".md" or ".markdown" or ".mdown" or ".mkd" or ".mkdn" or ".mdwn";
}
