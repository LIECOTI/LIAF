using System.Text.Json;
using LIAF.Core.Services;
using LIAF.Modules.FirmwareDownloader.Models;

namespace LIAF_App.Helpers;

public sealed class UserSettingsData
{
    public bool OnboardingCompleted { get; set; }
    public string Language { get; set; } = "system";
    public string Theme { get; set; } = "system";
    public string Mode { get; set; } = "advanced";
    public string PreferredMirror { get; set; } = XiaomiFirmwareEntry.RecommendedMirror;
    public bool EmulatorEnabled { get; set; }
    public string EmulatorMode { get; set; } = "adb";
}

public static class AppSettings
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LIAF",
        "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static UserSettingsData Current { get; private set; } = Load();

    public static bool IsSimpleMode =>
        string.Equals(Current.Mode, "simple", StringComparison.OrdinalIgnoreCase);

    public static event Action? SettingsChanged;
    public static event Action? SetupWizardRequested;

    private static UserSettingsData Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var data = JsonSerializer.Deserialize<UserSettingsData>(json);
                if (data is not null)
                {
                    if (string.IsNullOrWhiteSpace(data.PreferredMirror))
                    {
                        data.PreferredMirror = XiaomiFirmwareEntry.RecommendedMirror;
                    }
                    EmulatedCommandRunner.IsEnabled = data.EmulatorEnabled;
                    EmulatedCommandRunner.SimulatedMode = string.IsNullOrWhiteSpace(data.EmulatorMode) ? "adb" : data.EmulatorMode;
                    return data;
                }
            }
        }
        catch
        {
            // Fall back to defaults on unreadable config.
        }

        return new UserSettingsData();
    }

    public static void Save(bool notify = true)
    {
        EmulatedCommandRunner.IsEnabled = Current.EmulatorEnabled;
        EmulatedCommandRunner.SimulatedMode = string.IsNullOrWhiteSpace(Current.EmulatorMode) ? "adb" : Current.EmulatorMode;

        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
            // Ignore write errors so UI stays responsive.
        }

        if (notify)
        {
            SettingsChanged?.Invoke();
        }
    }

    public static void RequestSetupWizard() => SetupWizardRequested?.Invoke();
}
