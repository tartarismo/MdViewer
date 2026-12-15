using System.IO;
using System.Net;
using System.Text;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace MdViewer.Rendering;

/// <summary>Converte Markdown in HTML (pipeline GitHub-like + blocchi Mermaid).</summary>
public static class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        // Id dei titoli stile GitHub (prima di UseAdvancedExtensions, che altrimenti registra i default)
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseAdvancedExtensions()
        .UseYamlFrontMatter()
        .UseEmojiAndSmiley(enableSmileys: false)
        .Build();

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // File "ANSI" salvati da Windows in italiano: Windows-1252 (€, ’, “ ” in 0x80–0x9F, che Latin-1 non ha)
    private static readonly Encoding Ansi = GetWindows1252();

    private static Encoding GetWindows1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }

    /// <summary>Legge il file: UTF-8 (con o senza BOM), UTF-16 con BOM, altrimenti Windows-1252.</summary>
    public static string ReadText(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return DecodeBytes(bytes);
    }

    internal static string DecodeBytes(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Ansi.GetString(bytes);
        }
    }

    public static string ToHtml(string markdown)
    {
        var document = Markdown.Parse(markdown, Pipeline);
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);

        var original = renderer.ObjectRenderers.FindExact<CodeBlockRenderer>();
        if (original is not null)
        {
            var index = renderer.ObjectRenderers.IndexOf(original);
            renderer.ObjectRenderers[index] = new MermaidAwareCodeBlockRenderer(original);
        }

        renderer.Render(document);
        writer.Flush();
        return writer.ToString();
    }

    /// <summary>```mermaid → &lt;pre class="mermaid"&gt; (sorgente escapato), gli altri blocchi invariati.</summary>
    private sealed class MermaidAwareCodeBlockRenderer(CodeBlockRenderer inner) : HtmlObjectRenderer<CodeBlock>
    {
        protected override void Write(HtmlRenderer renderer, CodeBlock obj)
        {
            if (obj is FencedCodeBlock fenced &&
                string.Equals(fenced.Info?.Trim(), "mermaid", StringComparison.OrdinalIgnoreCase))
            {
                var source = fenced.Lines.ToString();
                renderer.EnsureLine();
                renderer.Write("<div class=\"mermaid-block\"><pre class=\"mermaid\">");
                renderer.Write(WebUtility.HtmlEncode(source));
                renderer.Write("</pre></div>");
                renderer.WriteLine();
                return;
            }

            inner.Write(renderer, obj);
        }
    }
}
