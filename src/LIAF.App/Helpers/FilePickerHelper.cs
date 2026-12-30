using Windows.Storage.Pickers;
using WinRT.Interop;

namespace LIAF_App.Helpers;

public static class FilePickerHelper
{
    public static async Task<string?> PickSingleFileAsync(params string[] fileTypes)
    {
        if (App.MainWindow is null)
        {
            return null;
        }

        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.Downloads
        };

        if (fileTypes.Length == 0)
        {
            picker.FileTypeFilter.Add("*");
        }
        else
        {
            foreach (var ext in fileTypes)
            {
                picker.FileTypeFilter.Add(ext.StartsWith('.') ? ext : $".{ext}");
            }
        }

        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }
}
