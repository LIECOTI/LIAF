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

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        AppWindow.SetIcon("Assets/AppIcon.ico");

        AppState.StateChanged += () => DispatcherQueue.TryEnqueue(UpdateSidebar);
        UpdateSidebar();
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
        if (args.IsSettingsSelected)
        {
            NavFrame.Navigate(typeof(SettingsPage), null, InstantTransition);
            return;
        }

        if (args.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        var pageType = item.Tag switch
        {
            "home" => typeof(HomePage),
            "adbfastboot" => typeof(AdbFastbootPage),
            "downloads" => typeof(DownloadsPage),
            "edl" => typeof(EdlPage),
            "mtk" => typeof(MtkPage),
            "samsung" => typeof(SamsungPage),
            "about" => typeof(AboutPage),
            _ => null
        };

        if (pageType is not null && NavFrame.CurrentSourcePageType != pageType)
        {
            NavFrame.Navigate(pageType, null, InstantTransition);
        }
    }
}
