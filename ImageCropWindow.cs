using CodexSkinStudio.Models;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Storage;

namespace CodexSkinStudio;

public sealed class ImageCropWindow : Window
{
    private readonly string _sourcePath;
    private readonly SkinTarget _target;
    private readonly ImageCropper _cropper = new()
    {
        CropShape = CropShape.Rectangular,
        ThumbPlacement = ThumbPlacement.Corners,
        MinCroppedPixelLength = 320,
        MinSelectedLength = 100
    };
    private readonly Button _applyButton = new() { Content = "采用裁剪", IsEnabled = false };
    private readonly InfoBar _infoBar = new() { IsOpen = false, IsClosable = true };
    private readonly TaskCompletionSource<string?> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ImageCropWindow(string sourcePath, SkinTarget target)
    {
        _sourcePath = sourcePath;
        _target = target;
        var definition = SkinTargetCatalog.Get(target);
        _cropper.AspectRatio = target == SkinTarget.Sidebar ? 2d / 3d : 3d / 2d;

        Title = $"裁剪{definition.DisplayName}图片";
        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1080, 800));
        Content = BuildContent(definition);
        Closed += (_, _) => _completion.TrySetResult(null);
    }

    public static async Task<string?> ShowAsync(string sourcePath, SkinTarget target)
    {
        var window = new ImageCropWindow(sourcePath, target);
        window.Activate();
        await window.LoadAsync();
        return await window._completion.Task;
    }

    private UIElement BuildContent(SkinTargetDefinition definition)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var titleBar = new TitleBar { Title = "框选图片范围", Subtitle = $"{definition.DisplayName} · {definition.Size}" };
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(titleBar);
        root.Children.Add(titleBar);

        var stage = new Border
        {
            Margin = new Thickness(20, 12, 20, 12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray),
            Child = _cropper
        };
        Grid.SetRow(stage, 1);
        root.Children.Add(stage);

        var reset = new Button { Content = new FontIcon { Glyph = "\uE777" } };
        ToolTipService.SetToolTip(reset, "重置裁剪范围");
        reset.Click += (_, _) => _cropper.Reset();
        var cancel = new Button { Content = "取消" };
        cancel.Click += (_, _) => Close();
        _applyButton.Click += Apply_Click;
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out var style) && style is Style accentStyle)
        {
            _applyButton.Style = accentStyle;
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(reset);
        actions.Children.Add(cancel);
        actions.Children.Add(_applyButton);
        var footer = new Grid { Margin = new Thickness(20, 0, 20, 18), ColumnSpacing = 12 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(_infoBar);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        return root;
    }

    private async Task LoadAsync()
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(_sourcePath);
            await _cropper.LoadImageFromFile(file);
            _applyButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _infoBar.Title = "图片无法打开";
            _infoBar.Message = ex.Message;
            _infoBar.Severity = InfoBarSeverity.Error;
            _infoBar.IsOpen = true;
        }
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        _applyButton.IsEnabled = false;
        try
        {
            var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("Cropped", CreationCollisionOption.OpenIfExists);
            var file = await folder.CreateFileAsync($"crop-{_target.ToString().ToLowerInvariant()}-{DateTime.Now:yyyyMMdd-HHmmss}.png", CreationCollisionOption.GenerateUniqueName);
            using var stream = await file.OpenAsync(FileAccessMode.ReadWrite);
            await _cropper.SaveAsync(stream, BitmapFileFormat.Png, true);
            _completion.TrySetResult(file.Path);
            Close();
        }
        catch (Exception ex)
        {
            _infoBar.Title = "裁剪失败";
            _infoBar.Message = ex.Message;
            _infoBar.Severity = InfoBarSeverity.Error;
            _infoBar.IsOpen = true;
            _applyButton.IsEnabled = true;
        }
    }
}
