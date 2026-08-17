using Microsoft.UI.Xaml;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace CodexSkinStudio.Services;

public static class PickerService
{
    public static async Task<string?> PickImageAsync(Window owner)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail
        };
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(owner));
        return (await picker.PickSingleFileAsync())?.Path;
    }

    public static async Task<string?> PickFolderAsync(Window owner)
    {
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(owner));
        return (await picker.PickSingleFolderAsync())?.Path;
    }

    public static async Task<string?> SaveImageAsync(Window owner, string sourcePath, string suggestedName)
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            SuggestedFileName = suggestedName
        };
        picker.FileTypeChoices.Add("PNG 图片", new List<string> { ".png" });
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(owner));
        StorageFile? destination = await picker.PickSaveFileAsync();
        if (destination is null)
        {
            return null;
        }

        var source = await StorageFile.GetFileFromPathAsync(sourcePath);
        await source.CopyAndReplaceAsync(destination);
        return destination.Path;
    }
}
