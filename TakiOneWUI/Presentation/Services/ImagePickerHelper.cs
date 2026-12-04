using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TakiOneWUI.Presentation.Services;

/// <summary>
/// Helpers seguros de WinUI 3 para selección de imágenes locales (FileOpenPicker con HWND)
/// y carga optimizada de BitmapImage con DecodePixelWidth.
/// </summary>
public static class ImagePickerHelper
{
    public static async Task<string?> PickImageFilePathAsync(Microsoft.UI.Xaml.Window? ownerWindow = null)
    {
        var window = ownerWindow ?? App.MainAppWindow;
        if (window is null)
            return null;

        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.Thumbnail,
            SuggestedStartLocation = PickerLocationId.PicturesLibrary
        };

        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".bmp");

        var hwnd = WindowNative.GetWindowHandle(window);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickExcelFilePathAsync(Microsoft.UI.Xaml.Window? ownerWindow = null)
    {
        var window = ownerWindow ?? App.MainAppWindow;
        if (window is null)
            return null;

        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.List,
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };

        picker.FileTypeFilter.Add(".xlsx");

        var hwnd = WindowNative.GetWindowHandle(window);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickSaveExcelFilePathAsync(string suggestedFileName = "Plantilla_Inventario_TakiOne.xlsx", Microsoft.UI.Xaml.Window? ownerWindow = null)
    {
        var window = ownerWindow ?? App.MainAppWindow;
        if (window is null)
            return null;

        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = suggestedFileName
        };

        picker.FileTypeChoices.Add("Libro de Excel (.xlsx)", new List<string> { ".xlsx" });

        var hwnd = WindowNative.GetWindowHandle(window);
        InitializeWithWindow.Initialize(picker, hwnd);

        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    public static BitmapImage? TryLoadBitmapImage(string? absolutePath, int decodePixelWidth = 140)
    {
        if (string.IsNullOrWhiteSpace(absolutePath) || !File.Exists(absolutePath))
            return null;

        try
        {
            var uri = new Uri(absolutePath);
            return new BitmapImage
            {
                CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                DecodePixelWidth = decodePixelWidth,
                UriSource = uri
            };
        }
        catch
        {
            return null;
        }
    }
}
