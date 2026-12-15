using System.Text;
using MdViewer.Rendering;

namespace MdViewer.Tests;

public class MarkdownRendererTests
{
    [Fact]
    public void MermaidBlock_DiventaPreMermaid_ConSorgenteEscapato()
    {
        var html = MarkdownRenderer.ToHtml("```mermaid\ngraph TD\n  A-->B[\"<b>x</b>\"]\n```\n");

        Assert.Contains("<pre class=\"mermaid\">", html);
        Assert.Contains("A--&gt;B", html);
        Assert.Contains("&lt;b&gt;", html);
        Assert.DoesNotContain("<code", html);
    }

    [Fact]
    public void CodeBlock_NonMermaid_ResaConClasseLinguaggio()
    {
        var html = MarkdownRenderer.ToHtml("```csharp\nvar x = 1;\n```\n");

        Assert.Contains("<pre><code class=\"language-csharp\">", html);
        Assert.DoesNotContain("mermaid", html);
    }

    [Fact]
    public void Titoli_HannoIdStileGitHub()
    {
        var html = MarkdownRenderer.ToHtml("# Introduzione generale\n\n## Dettagli tecnici\n");

        Assert.Contains("id=\"introduzione-generale\"", html);
        Assert.Contains("id=\"dettagli-tecnici\"", html);
    }

    [Fact]
    public void TabelleETaskList_Supportate()
    {
        var html = MarkdownRenderer.ToHtml("| a | b |\n|---|---|\n| 1 | 2 |\n\n- [x] fatto\n- [ ] da fare\n");

        Assert.Contains("<table>", html);
        Assert.Contains("type=\"checkbox\"", html);
        Assert.Contains("disabled", html);
    }

    [Fact]
    public void FrontMatter_NonVieneMostrato()
    {
        var html = MarkdownRenderer.ToHtml("---\ntitle: Segreto\n---\n# Corpo\n");

        Assert.DoesNotContain("Segreto", html);
        Assert.Contains("Corpo", html);
    }

    [Fact]
    public void HtmlGrezzo_Conservato()
    {
        var html = MarkdownRenderer.ToHtml("riga<br>a capo\n\n<details><summary>Apri</summary>dentro</details>\n");

        Assert.Contains("<br>", html);
        Assert.Contains("<details>", html);
    }

    [Fact]
    public void Decode_Utf8ConBom_RimuoveBom()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("# Città")).ToArray();

        Assert.Equal("# Città", MarkdownRenderer.DecodeBytes(bytes));
    }

    [Fact]
    public void Decode_Ansi1252_EuroEApostrofoTipografico()
    {
        // "perché costa 5 € l’uno" in Windows-1252: é=0xE9, €=0x80, ’=0x92
        var bytes = new byte[] { 0x70, 0x65, 0x72, 0x63, 0x68, 0xE9, 0x20, 0x35, 0x20, 0x80, 0x20, 0x6C, 0x92, 0x75, 0x6E, 0x6F };

        Assert.Equal("perché 5 € l’uno", MarkdownRenderer.DecodeBytes(bytes));
    }

    [Fact]
    public void Smiley_NonConvertiti_EmojiSi()
    {
        var html = MarkdownRenderer.ToHtml("ciao :) :smile:");

        Assert.Contains(":)", html);
        Assert.DoesNotContain(":smile:", html);
    }
}
