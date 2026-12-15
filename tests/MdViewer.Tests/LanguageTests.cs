using System.Globalization;
using System.Text.Json;
using MdViewer.Services;

namespace MdViewer.Tests;

public class LanguageTests
{
    [Theory]
    [InlineData("system", "it-CH", "it")]
    [InlineData("system", "en-US", "en")]
    [InlineData("system", "fr-FR", "en")]
    [InlineData("en", "it-IT", "en")]
    [InlineData("it", "en-GB", "it")]
    [InlineData("unknown", "it-IT", "it")]
    public void LanguagePreference(string choice, string culture, string expected)
    {
        var settings = new AppSettings { Language = choice };
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Equal(expected, restored.ResolveLanguage(new CultureInfo(culture)));
    }

    [Fact]
    public void ExistingSettingsFollowWindows() =>
        Assert.Equal("system", JsonSerializer.Deserialize<AppSettings>("{}")!.Language);
}
