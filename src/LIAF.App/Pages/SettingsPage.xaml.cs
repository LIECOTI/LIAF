using LIAF.Core.Services;
using LIAF.Modules.FirmwareDownloader.Services;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        InitializeComponent();
        AdbPathText.Text = ToolLocator.GetAdbPath();
        FastbootPathText.Text = ToolLocator.GetFastbootPath();
        CachePathText.Text = new XiaomiTrackerService().CachePath;
    }
}
