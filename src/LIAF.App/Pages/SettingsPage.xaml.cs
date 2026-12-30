using LIAF.Core.Services;
using LIAF.Modules.FirmwareDownloader.Models;
using LIAF.Modules.FirmwareDownloader.Services;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _syncing;

    public SettingsPage()
    {
        InitializeComponent();
        AdbPathText.Text = ToolLocator.GetAdbPath();
        FastbootPathText.Text = ToolLocator.GetFastbootPath();
        CachePathText.Text = new XiaomiTrackerService().CachePath;

        SyncFromSettings();
        ApplyLocalization();
        AppSettings.SettingsChanged += () => DispatcherQueue.TryEnqueue(() =>
        {
            SyncFromSettings();
            ApplyLocalization();
        });
    }

    private void SyncFromSettings()
    {
        _syncing = true;

        LangCombo.Items.Clear();
        var langIdx = 0;
        for (var i = 0; i < LocalizationService.Languages.Count; i++)
        {
            var (code, label) = LocalizationService.Languages[i];
            LangCombo.Items.Add(new ComboBoxItem { Content = label, Tag = code });
            if (string.Equals(code, AppSettings.Current.Language, StringComparison.OrdinalIgnoreCase))
            {
                langIdx = i;
            }
        }
        LangCombo.SelectedIndex = langIdx;

        ThemeCombo.SelectedIndex = AppSettings.Current.Theme.ToLowerInvariant() switch
        {
            "dark" => 1,
            "light" => 2,
            _ => 0
        };

        ModeCombo.SelectedIndex = AppSettings.IsSimpleMode ? 0 : 1;

        MirrorCombo.Items.Clear();
        var rec = LocalizationService.T("recommended");
        var mirrorIdx = 0;
        for (var i = 0; i < XiaomiFirmwareEntry.OfficialMirrors.Count; i++)
        {
            var host = XiaomiFirmwareEntry.OfficialMirrors[i];
            var display = i == 0 ? $"{host} ({rec})" : host;
            MirrorCombo.Items.Add(new ComboBoxItem { Content = display, Tag = host });
            if (string.Equals(host, AppSettings.Current.PreferredMirror, StringComparison.OrdinalIgnoreCase))
            {
                mirrorIdx = i;
            }
        }
        MirrorCombo.SelectedIndex = mirrorIdx;

        EmulatorToggle.IsOn = AppSettings.Current.EmulatorEnabled;
        EmulatorModeCombo.SelectedIndex = AppSettings.Current.EmulatorMode.ToLowerInvariant() switch
        {
            "fastboot" => 1,
            "recovery" => 2,
            "sideload" => 3,
            _ => 0
        };

        _syncing = false;
    }

    private void ApplyLocalization()
    {
        LblGeneral.Text = LocalizationService.T("settings_general");
        LblLanguage.Text = LocalizationService.T("settings_language");
        LblTheme.Text = LocalizationService.T("settings_theme");
        LblMode.Text = LocalizationService.T("settings_mode");
        LblMirror.Text = LocalizationService.T("settings_mirror");
        LblPaths.Text = LocalizationService.T("settings_paths");
        WizardButton.Content = LocalizationService.T("settings_wizard");
        SavedBadge.Text = LocalizationService.T("settings_saved");

        ThemeItemSystem.Content = LocalizationService.T("theme_system");
        ThemeItemDark.Content = LocalizationService.T("theme_dark");
        ThemeItemLight.Content = LocalizationService.T("theme_light");
        ModeItemSimple.Content = LocalizationService.T("setup_mode_simple");
        ModeItemAdvanced.Content = LocalizationService.T("setup_mode_advanced");
    }

    private async void FlashSaved()
    {
        SavedBadge.Opacity = 1;
        await Task.Delay(1200);
        SavedBadge.Opacity = 0;
    }

    private void LangCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        if (LangCombo.SelectedItem is ComboBoxItem { Tag: string code })
        {
            AppSettings.Current.Language = code;
            AppSettings.Save();
            FlashSaved();
        }
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        if (ThemeCombo.SelectedItem is ComboBoxItem { Tag: string theme })
        {
            AppSettings.Current.Theme = theme;
            AppSettings.Save();
            FlashSaved();
        }
    }

    private void ModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        if (ModeCombo.SelectedItem is ComboBoxItem { Tag: string mode })
        {
            AppSettings.Current.Mode = mode;
            AppSettings.Save();
            FlashSaved();
        }
    }

    private void MirrorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        if (MirrorCombo.SelectedItem is ComboBoxItem { Tag: string host })
        {
            AppSettings.Current.PreferredMirror = host;
            AppSettings.Save();
            FlashSaved();
        }
    }

    private async void EmulatorToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        AppSettings.Current.EmulatorEnabled = EmulatorToggle.IsOn;
        AppSettings.Save();
        FlashSaved();
        await AppState.RefreshAsync();
    }

    private async void EmulatorModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        if (EmulatorModeCombo.SelectedItem is ComboBoxItem { Tag: string mode })
        {
            AppSettings.Current.EmulatorMode = mode;
            AppSettings.Save();
            FlashSaved();
            if (AppSettings.Current.EmulatorEnabled)
            {
                await AppState.RefreshAsync();
            }
        }
    }

    private void WizardButton_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.RequestSetupWizard();
    }
}
