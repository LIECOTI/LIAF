using LIAF_App.Helpers;
using LIAF_App.Pages;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace LIAF_App;

public sealed partial class MainWindow : Window
{
    private static readonly SuppressNavigationTransitionInfo InstantTransition = new();
    private bool _syncingSetup;
    private bool _startupDone;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        AppWindow.SetIcon("Assets/AppIcon.ico");

        PopulateSetupControls();
        ApplySettings();

        AppState.StateChanged += () => DispatcherQueue.TryEnqueue(UpdateSidebar);
        AppSettings.SettingsChanged += () => DispatcherQueue.TryEnqueue(ApplySettings);
        AppSettings.SetupWizardRequested += () => DispatcherQueue.TryEnqueue(ShowOnboarding);

        UpdateSidebar();
        RootGrid.Loaded += RootGrid_Loaded;
    }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (_startupDone) return;
        _startupDone = true;

        StartupStatusText.Text = LocalizationService.T("loading_init");
        StartupProgressBar.Value = 25;
        await Task.Yield();

        StartupStatusText.Text = LocalizationService.T("loading_devices");
        StartupProgressBar.Value = 65;

        try
        {
            await AppState.RefreshAsync();
        }
        catch
        {
            // Keep app usable even if adb/fastboot fails at launch.
        }

        StartupStatusText.Text = LocalizationService.T("loading_done");
        StartupProgressBar.Value = 100;
        await Task.Delay(120);
        LoadingOverlay.Visibility = Visibility.Collapsed;

        if (!AppSettings.Current.OnboardingCompleted)
        {
            ShowOnboarding();
        }
    }

    private void PopulateSetupControls()
    {
        _syncingSetup = true;
        SetupLangCombo.Items.Clear();
        foreach (var (code, label) in LocalizationService.Languages)
        {
            SetupLangCombo.Items.Add(new ComboBoxItem { Content = label, Tag = code });
        }

        var langIdx = 0;
        for (var i = 0; i < LocalizationService.Languages.Count; i++)
        {
            if (string.Equals(LocalizationService.Languages[i].Code, AppSettings.Current.Language, StringComparison.OrdinalIgnoreCase))
            {
                langIdx = i;
                break;
            }
        }
        SetupLangCombo.SelectedIndex = langIdx;

        SetupThemeCombo.SelectedIndex = AppSettings.Current.Theme.ToLowerInvariant() switch
        {
            "dark" => 1,
            "light" => 2,
            _ => 0
        };

        if (AppSettings.IsSimpleMode)
            SetupModeSimpleRadio.IsChecked = true;
        else
            SetupModeAdvancedRadio.IsChecked = true;

        _syncingSetup = false;
    }

    private void ShowOnboarding()
    {
        PopulateSetupControls();
        OnboardingOverlay.Visibility = Visibility.Visible;
    }

    private void ApplySettings()
    {
        // Theme
        RootGrid.RequestedTheme = AppSettings.Current.Theme.ToLowerInvariant() switch
        {
            "dark" => ElementTheme.Dark,
            "light" => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        // Localization
        NavHome.Content = LocalizationService.T("nav_home");
        NavApps.Content = LocalizationService.T("nav_apps");
        NavFiles.Content = LocalizationService.T("nav_files");
        NavFlash.Content = LocalizationService.T("nav_flash");
        NavDownloads.Content = LocalizationService.T("nav_downloads");
        NavEdl.Content = LocalizationService.T("nav_edl");
        NavMtk.Content = LocalizationService.T("nav_mtk");
        NavSamsung.Content = LocalizationService.T("nav_samsung");
        NavAbout.Content = LocalizationService.T("nav_about");
        NavSettings.Content = LocalizationService.T("nav_settings");

        LblSideStatus.Text = LocalizationService.T("side_status");
        LblSideCode.Text = LocalizationService.T("side_code");
        LblSideBl.Text = LocalizationService.T("side_bl");
        LblSideSlot.Text = LocalizationService.T("side_slot");

        SetupTitleText.Text = LocalizationService.T("setup_title");
        SetupSubtitleText.Text = LocalizationService.T("setup_subtitle");
        SetupLangLabel.Text = LocalizationService.T("setup_lang");
        SetupThemeLabel.Text = LocalizationService.T("setup_theme");
        SetupModeLabel.Text = LocalizationService.T("setup_mode");
        SetupThemeSystem.Content = LocalizationService.T("theme_system");
        SetupThemeDark.Content = LocalizationService.T("theme_dark");
        SetupThemeLight.Content = LocalizationService.T("theme_light");
        SetupModeSimpleTitle.Text = LocalizationService.T("setup_mode_simple");
        SetupModeSimpleDesc.Text = LocalizationService.T("setup_mode_simple_desc");
        SetupModeAdvancedTitle.Text = LocalizationService.T("setup_mode_advanced");
        SetupModeAdvancedDesc.Text = LocalizationService.T("setup_mode_advanced_desc");
        SetupStartButton.Content = LocalizationService.T("setup_start");

        // Mode visibility
        var advancedVis = AppSettings.IsSimpleMode ? Visibility.Collapsed : Visibility.Visible;
        NavApps.Visibility = advancedVis;
        NavFiles.Visibility = advancedVis;
        NavEdl.Visibility = advancedVis;
        NavMtk.Visibility = advancedVis;
        NavSamsung.Visibility = advancedVis;

        if (AppSettings.IsSimpleMode && NavView.SelectedItem is NavigationViewItem selected &&
            selected.Tag is "apps" or "files" or "edl" or "mtk" or "samsung")
        {
            NavView.SelectedItem = NavHome;
        }
    }

    private void SetupLangCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSetup) return;
        if (SetupLangCombo.SelectedItem is ComboBoxItem { Tag: string code })
        {
            AppSettings.Current.Language = code;
            AppSettings.Save();
        }
    }

    private void SetupThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSetup) return;
        if (SetupThemeCombo.SelectedItem is ComboBoxItem { Tag: string theme })
        {
            AppSettings.Current.Theme = theme;
            AppSettings.Save();
        }
    }

    private void SetupMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingSetup) return;
        AppSettings.Current.Mode = SetupModeSimpleRadio.IsChecked == true ? "simple" : "advanced";
        AppSettings.Save();
    }

    private void SetupStartButton_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.OnboardingCompleted = true;
        AppSettings.Save();
        OnboardingOverlay.Visibility = Visibility.Collapsed;
    }

    private void UpdateSidebar()
    {
        var s = AppState.CurrentSnapshot;
        SideStatus.Text = s.Status;
        SideCode.Text = s.CodeName;
        SideBl.Text = s.Bootloader;
        SideSlot.Text = s.Slot;
    }

    private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        var pageType = item.Tag switch
        {
            "home" => typeof(HomePage),
            "apps" => typeof(AppsPage),
            "files" => typeof(FilesPage),
            "adbfastboot" => typeof(AdbFastbootPage),
            "downloads" => typeof(DownloadsPage),
            "edl" => typeof(EdlPage),
            "mtk" => typeof(MtkPage),
            "samsung" => typeof(SamsungPage),
            "about" => typeof(AboutPage),
            "settings" => typeof(SettingsPage),
            _ => null
        };

        if (pageType is not null && NavFrame.CurrentSourcePageType != pageType)
        {
            NavFrame.Navigate(pageType, null, InstantTransition);
        }
    }
}
