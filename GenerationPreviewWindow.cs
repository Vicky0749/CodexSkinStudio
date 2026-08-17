using CodexSkinStudio.Models;
using CodexSkinStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace CodexSkinStudio;

public sealed class GenerationPreviewWindow : Window
{
    private readonly ImageGenerationService _imageService;
    private readonly AppSettings _settings;
    private readonly string _apiKey;
    private readonly SkinTarget _target;
    private readonly string _prompt;
    private readonly string? _referenceImagePath;
    private readonly Image _generatedImage = new() { Stretch = Stretch.Uniform };
    private readonly ProgressRing _generationProgress = new() { Width = 44, Height = 44 };
    private readonly TextBlock _statusText = new() { Text = "准备生成" };
    private readonly StackPanel _emptyState;
    private readonly Border _safeZone = new() { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(6), Opacity = 0.64 };
    private readonly InfoBar _infoBar = new() { IsOpen = false, IsClosable = true };
    private readonly Button _acceptButton = new() { Content = "采用", IsEnabled = false };
    private CancellationTokenSource? _cancellation;
    private string? _generatedPath;

    public event EventHandler<string>? Accepted;

    public GenerationPreviewWindow(ImageGenerationService imageService, AppSettings settings, string apiKey, SkinTarget target, string prompt, string? referenceImagePath)
    {
        _imageService = imageService;
        _settings = settings;
        _apiKey = apiKey;
        _target = target;
        _prompt = prompt;
        _referenceImagePath = referenceImagePath;
        _emptyState = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 10,
            Children = { _generationProgress, _statusText }
        };

        Title = "生图预览";
        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1040, 760));
        Content = BuildContent();
        ConfigureSafeZone();
    }

    private UIElement BuildContent()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var definition = SkinTargetCatalog.Get(_target);
        var titleBar = new TitleBar { Title = "生图预览", Subtitle = definition.DisplayName + " · " + definition.Size };
        root.Children.Add(titleBar);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(titleBar);

        _safeZone.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var stageGrid = new Grid();
        stageGrid.Children.Add(_generatedImage);
        stageGrid.Children.Add(_emptyState);
        stageGrid.Children.Add(_safeZone);
        var stage = new Border
        {
            Margin = new Thickness(20, 14, 20, 12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray),
            Child = stageGrid
        };
        Grid.SetRow(stage, 1);
        root.Children.Add(stage);

        var regenerate = new Button { Content = "重新生成" };
        regenerate.Click += async (_, _) => await GenerateAsync();
        var save = new Button { Content = "保存" };
        save.Click += Save_Click;
        _acceptButton.Click += Accept_Click;
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(regenerate);
        actions.Children.Add(save);
        actions.Children.Add(_acceptButton);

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

    public async Task GenerateAsync()
    {
        _cancellation?.Cancel();
        _cancellation = new CancellationTokenSource();
        _generationProgress.IsActive = true;
        _statusText.Text = "正在生成...";
        _emptyState.Visibility = Visibility.Visible;
        _acceptButton.IsEnabled = false;
        _infoBar.IsOpen = false;
        try
        {
            var result = await _imageService.GenerateAsync(_settings, _apiKey, _target, _prompt, _referenceImagePath, _cancellation.Token);
            _generatedPath = result.FilePath;
            await ImageLoader.SetSourceAsync(_generatedImage, _generatedPath);
            _emptyState.Visibility = Visibility.Collapsed;
            _acceptButton.IsEnabled = true;
            if (!string.IsNullOrWhiteSpace(result.RevisedPrompt))
            {
                _infoBar.Title = "已生成";
                _infoBar.Message = result.RevisedPrompt;
                _infoBar.Severity = InfoBarSeverity.Success;
                _infoBar.IsOpen = true;
            }
        }
        catch (OperationCanceledException)
        {
            _statusText.Text = "已取消";
        }
        catch (Exception ex)
        {
            _statusText.Text = "生成失败";
            _infoBar.Title = "生成失败";
            _infoBar.Message = ex.Message;
            _infoBar.Severity = InfoBarSeverity.Error;
            _infoBar.IsOpen = true;
        }
        finally
        {
            _generationProgress.IsActive = false;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_generatedPath is not null)
            await PickerService.SaveImageAsync(this, _generatedPath, $"codex-{_target.ToString().ToLowerInvariant()}-{DateTime.Now:yyyyMMdd-HHmm}");
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        if (_generatedPath is null) return;
        Accepted?.Invoke(this, _generatedPath);
        Close();
    }

    private void ConfigureSafeZone()
    {
        _safeZone.HorizontalAlignment = _target == SkinTarget.Home ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        _safeZone.VerticalAlignment = _target == SkinTarget.Sidebar ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        _safeZone.Width = _target == SkinTarget.Home ? 360 : double.NaN;
        _safeZone.Height = _target == SkinTarget.Sidebar ? 300 : double.NaN;
        _safeZone.Margin = _target switch
        {
            SkinTarget.Home => new Thickness(36),
            SkinTarget.Sidebar => new Thickness(64, 40, 64, 0),
            _ => new Thickness(42, 42, 220, 42)
        };
    }
}
