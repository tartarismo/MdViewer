using MdViewer.Web;

namespace MdViewer.Tests;

public class DocumentLocationTests
{
    [Fact]
    public void BaseUrl_CodificaSpaziEAccenti()
    {
        var url = DocumentLocation.GetBaseUrl("doc-1.mdviewer", @"C:\Dati\Cartella con àccenti\file.md");

        Assert.Equal("https://doc-1.mdviewer/Dati/Cartella%20con%20%C3%A0ccenti/", url);
    }

    [Fact]
    public void BaseUrl_FileInRadice()
    {
        Assert.Equal("https://doc-1.mdviewer/", DocumentLocation.GetBaseUrl("doc-1.mdviewer", @"D:\readme.md"));
    }

    [Fact]
    public void BaseUrl_PercorsoUnc()
    {
        var url = DocumentLocation.GetBaseUrl("doc-1.mdviewer", @"\\server\share\docs\a.md");

        Assert.Equal("https://doc-1.mdviewer/docs/", url);
        Assert.Equal(@"\\server\share\", DocumentLocation.GetRoot(@"\\server\share\docs\a.md"));
    }

    [Fact]
    public void ToLocalPath_InverteGetBaseUrl()
    {
        var path = DocumentLocation.ToLocalPath(@"C:\", "/Dati/Cartella%20con%20%C3%A0ccenti/altro.md");

        Assert.Equal(@"C:\Dati\Cartella con àccenti\altro.md", path);
    }

    [Theory]
    [InlineData("a.md", true)]
    [InlineData("a.MARKDOWN", true)]
    [InlineData("a.txt", false)]
    public void IsMarkdown(string name, bool expected) => Assert.Equal(expected, DocumentLocation.IsMarkdown(name));
}
