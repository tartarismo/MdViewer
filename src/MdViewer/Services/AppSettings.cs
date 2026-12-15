using System.IO;
using System.Text.Json;

namespace MdViewer.Services;

/// <summary>Preferenze utente in %LocalAppData%\MdViewer\settings.json.</summary>
public sealed class AppSettings
{
    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MdViewer");

    private static string FilePath => Path.Combine(DataFolder, "settings.json");

    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 1100;
    public double Height { get; set; } = 820;
    public bool Maximized { get; set; }
    public string Language { get; set; } = "system";

    public string ResolveLanguage(System.Globalization.CultureInfo windowsLanguage) =>
        Language is "it" or "en" ? Language :
        windowsLanguage.TwoLetterISOLanguageName == "it" ? "it" : "en";

    [System.Text.Json.Serialization.JsonIgnore]
    public string UiLanguage => ResolveLanguage(System.Globalization.CultureInfo.CurrentUICulture);

    public string Text(string italian, string english) => UiLanguage == "it" ? italian : english;

    public string Theme { get; set; } = "system";
    public bool TocVisible { get; set; } = true;
    public double Zoom { get; set; } = 1.0;
    public bool DefaultBannerDismissed { get; set; }
    public bool ShellNotified { get; set; }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new AppSettings();
        }
        catch
        {
            // impostazioni corrotte: si riparte dai default
        }
        return new AppSettings();
    }

    public void Save(bool languageChanged = false)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            var current = Load();
            if (!languageChanged) Language = current.Language;
            // Più finestre aperte: si salva l'ultima, senza perdere i flag "una tantum" delle altre
            DefaultBannerDismissed |= current.DefaultBannerDismissed;
            ShellNotified |= current.ShellNotified;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch
        {
            // non bloccare l'app per un errore di scrittura delle preferenze
        }
    }
}
