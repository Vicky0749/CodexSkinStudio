using System.Diagnostics;
using CodexSkinStudio.Models;
using CodexSkinStudio.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using IOPath = System.IO.Path;

namespace CodexSkinStudio;

public sealed partial class MainPage : Page
{
    private readonly AppSettingsService _settingsService = new();
    private readonly ImageGenerationService _imageService = new();
    private readonly ThemeService _themeService = new();
    private readonly ThemeDraft _draft = new();
    private readonly SemaphoreSlim _applyGate = new(1, 1);
    private AppSettings _settings = new();
    private SkinTarget _currentTarget = SkinTarget.Home;
    private bool _isLoaded;

    private readonly NavigationView ShellNavigation = new()
    {
        IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
        IsSettingsVisible = false,
        PaneDisplayMode = NavigationViewPaneDisplayMode.Auto,
        OpenPaneLength = 200,
        CompactModeThresholdWidth = 900,
        ExpandedModeThresholdWidth = 1180
    };
    private readonly NavigationViewItem StudioNavItem = NavItem("制作主题", "studio", "\uE7C3");
    private readonly NavigationViewItem LayoutNavItem = NavItem("效果调整", "layout", "\uE8A4");
    private readonly NavigationViewItem ThemesNavItem = NavItem("主题库", "themes", "\uE790");
    private readonly NavigationViewItem SettingsNavItem = NavItem("设置", "settings", "\uE713");
    private readonly InfoBar GlobalInfoBar = new() { IsOpen = false, IsClosable = true, Margin = new Thickness(20, 12, 20, 0) };

    private readonly Grid StudioPage = new() { Visibility = Visibility.Collapsed };
    private readonly Grid LayoutPage = new() { Visibility = Visibility.Collapsed };
    private readonly Grid ThemesPage = new() { Visibility = Visibility.Collapsed };
    private readonly ScrollViewer SettingsPage = new() { Visibility = Visibility.Collapsed, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private readonly SelectorBar TargetSelector = new();
    private readonly SelectorBarItem HomeTargetItem = SelectorItem("主页（必选）", "Home", "\uE80F");
    private readonly SelectorBarItem SidebarTargetItem = SelectorItem("侧边栏（可选）", "Sidebar", "\uE700");
    private readonly SelectorBarItem ChatTargetItem = SelectorItem("聊天页（可选）", "Chat", "\uE8BD");
    private readonly Image TargetPreviewImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Grid TargetPreviewViewport = new() { Width = 900, Height = 600 };
    private readonly StackPanel EmptyPreviewState = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 10 };
    private readonly TextBlock PreviewBadgeText = new() { Text = "主页预览", FontSize = 12 };
    private readonly AppBarButton CropImageButton = new() { Label = "裁剪", Icon = new FontIcon { Glyph = "\uE7A8" }, IsEnabled = false };
    private readonly TextBlock TargetNameText = SectionTitle("主页图片");
    private readonly TextBlock TargetSpecText = new() { Text = "1536 x 1024", FontWeight = FontWeights.SemiBold };
    private readonly TextBlock TargetHintText = SecondaryText();
    private readonly TextBlock CurrentImagePathText = SecondaryText("未选择");
    private readonly TextBox PromptTextBox = new() { AcceptsReturn = true, Height = 126, PlaceholderText = "角色、服装、姿势、场景、色彩...", TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox UseReferenceCheckBox = new() { Content = "把当前图片作为角色参考", IsChecked = true };
    private readonly TextBox ThemeNameTextBox = new() { Text = "我的新皮肤" };
    private readonly TextBox ThemeSlugTextBox = new() { Text = "my-skin-2026" };

    private readonly SelectorBar LayoutModeSelector = new();
    private readonly SelectorBarItem FullscreenLayoutItem = new() { Text = "全屏画布", Tag = "fullscreen" };
    private readonly SelectorBarItem BannerLayoutItem = new() { Text = "顶部横幅", Tag = "banner" };
    private readonly Slider HomeZoomSlider = NewSlider(100, 320, 100);
    private readonly Slider HomeXSlider = NewSlider(0, 100, 70);
    private readonly Slider HomeYSlider = NewSlider(0, 100, 20);
    private readonly Slider OverlaySlider = NewSlider(20, 95, 65);
    private readonly Slider SidebarOpacitySlider = NewSlider(0, 42, 18);
    private readonly Slider SidebarYSlider = NewSlider(0, 100, 35);
    private readonly Slider ChatOpacitySlider = NewSlider(3, 14, 8);
    private readonly Slider ChatXSlider = NewSlider(0, 100, 65);
    private readonly ColorPicker AccentColorPicker = new() { IsAlphaEnabled = false };
    private readonly Image LayoutSidebarImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Image LayoutMainImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Rectangle LayoutMainWash = new() { Opacity = 0.40 };

    private readonly ListView ThemeList = new() { SelectionMode = ListViewSelectionMode.Single, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock RuntimeStatusText = SecondaryText("正在检查...");
    private readonly TextBlock DraftThemeSummaryText = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Image ThemeSidebarPreviewImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Image ThemeMainPreviewImage = new() { Stretch = Stretch.UniformToFill };
    private readonly Rectangle ThemeSidebarPreviewWash = new();
    private readonly Rectangle ThemeMainPreviewWash = new();
    private readonly StackPanel ThemeHomePreviewUi = new() { Spacing = 12 };
    private readonly StackPanel ThemeChatPreviewUi = new() { Spacing = 12, Visibility = Visibility.Collapsed };
    private readonly SelectorBar ThemePreviewSelector = new();
    private readonly SelectorBarItem ThemeHomePreviewItem = new() { Text = "主页", Tag = "home", Icon = new FontIcon { Glyph = "\uE80F" } };
    private readonly SelectorBarItem ThemeChatPreviewItem = new() { Text = "聊天页", Tag = "chat", Icon = new FontIcon { Glyph = "\uE8BD" } };
    private readonly SelectorBar ThemeApplyLayoutSelector = new();
    private readonly SelectorBarItem ThemeFullscreenLayoutItem = new() { Text = "全屏", Tag = "fullscreen" };
    private readonly SelectorBarItem ThemeBannerLayoutItem = new() { Text = "横幅", Tag = "banner" };
    private readonly TextBlock SelectedThemeTitleText = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock SelectedThemeMetaText = SecondaryText();
    private readonly Button ApplySelectedThemeButton = IconButton("应用所选主题", "\uE768");
    private InstalledTheme? _selectedTheme;

    private readonly TextBox ApiBaseUrlTextBox = new() { PlaceholderText = "https://example.com/v1" };
    private readonly TextBox ApiModelTextBox = new() { PlaceholderText = "gpt-image-1" };
    private readonly PasswordBox ApiKeyPasswordBox = new() { PasswordChar = "●" };
    private readonly CheckBox RememberApiKeyCheckBox = new() { Content = "使用 Windows 凭据库保存密钥" };
    private readonly ComboBox QualityComboBox = new();
    private readonly TextBox AutoSkinRootTextBox = new();
    private readonly NumberBox PortNumberBox = new() { Minimum = 1024, Maximum = 65535, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, Value = 9335 };

    public MainPage()
    {
        Content = BuildShell();
        Loaded += Page_Loaded;
    }

    private UIElement BuildShell()
    {
        ShellNavigation.MenuItems.Add(HomeNavItem);
        ShellNavigation.MenuItems.Add(StudioNavItem);
        ShellNavigation.MenuItems.Add(LayoutNavItem);
        ShellNavigation.MenuItems.Add(ThemesNavItem);
        ShellNavigation.FooterMenuItems.Add(SettingsNavItem);
        ShellNavigation.SelectionChanged += ShellNavigation_SelectionChanged;
        HomeNavItem.IsSelected = true;

        var host = new Grid();
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        host.Children.Add(GlobalInfoBar);

        BuildHomePage();
        BuildStudioPage();
        BuildLayoutPage();
        BuildThemesPage();
        BuildSettingsPage();
        foreach (var page in new FrameworkElement[] { HomePage, StudioPage, LayoutPage, ThemesPage, SettingsPage })
        {
            Grid.SetRow(page, 1);
            host.Children.Add(page);
        }
        ShellNavigation.Content = host;
        return ShellNavigation;
    }

    private void BuildStudioPage()
    {
        StudioPage.Margin = new Thickness(24, 18, 24, 24);
        StudioPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        StudioPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        StudioPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = Header("第 1 步：选择图片", "主页图片为必选；侧边栏和聊天页图片可稍后补充。", out var refresh);
        refresh.Click += RefreshStatus_Click;
        ToolTipService.SetToolTip(refresh, "刷新状态");
        AutomationProperties.SetName(refresh, "刷新状态");
        StudioPage.Children.Add(header);

        TargetSelector.Margin = new Thickness(0, 16, 0, 12);
        TargetSelector.Items.Add(HomeTargetItem);
        TargetSelector.Items.Add(SidebarTargetItem);
        TargetSelector.Items.Add(ChatTargetItem);
        TargetSelector.SelectionChanged += TargetSelector_SelectionChanged;
        Grid.SetRow(TargetSelector, 1);
        StudioPage.Children.Add(TargetSelector);

        var body = new Grid { ColumnSpacing = 24 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 420 });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });

        EmptyPreviewState.Children.Add(new FontIcon { Glyph = "\uEB9F", FontSize = 48 });
        EmptyPreviewState.Children.Add(SecondaryText("选择一张图片开始制作"));
        var emptyUpload = IconButton("选择图片", "\uE898");
        emptyUpload.MinWidth = 160;
        emptyUpload.FontSize = 18;
        emptyUpload.Padding = new Thickness(18, 10, 18, 10);
        emptyUpload.Click += UploadImage_Click;
        EmptyPreviewState.Children.Add(emptyUpload);
        TargetPreviewViewport.Children.Add(TargetPreviewImage);
        TargetPreviewViewport.Children.Add(EmptyPreviewState);
        TargetPreviewViewport.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16), Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(4), Background = SurfaceBrush(), Child = PreviewBadgeText });
        var previewViewbox = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(14), Child = TargetPreviewViewport };
        var preview = new Border { MinHeight = 420, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = CardStrokeBrush(), Background = CardBrush(), Child = previewViewbox };
        body.Children.Add(preview);

        var controls = new StackPanel { Spacing = 8 };
        controls.Children.Add(TargetNameText);
        controls.Children.Add(TargetSpecText);
        controls.Children.Add(TargetHintText);
        var commandBar = new CommandBar { DefaultLabelPosition = CommandBarDefaultLabelPosition.Right };
        commandBar.PrimaryCommands.Add(Command("上传", "\uE898", UploadImage_Click));
        CropImageButton.Click += CropImage_Click;
        commandBar.PrimaryCommands.Add(CropImageButton);
        commandBar.PrimaryCommands.Add(Command("清除", "\uE74D", ClearImage_Click));
        controls.Children.Add(commandBar);
        AddField(controls, "当前图片", CurrentImagePathText);
        var aiControls = new StackPanel { Spacing = 8 };
        aiControls.Children.Add(SecondaryText("只有需要 AI 生成图片时才填写。普通换肤可以跳过。"));
        AddField(aiControls, "创作要求", PromptTextBox);
        aiControls.Children.Add(UseReferenceCheckBox);
        var generate = IconButton("AI 生成图片", "\uE945");
        generate.HorizontalAlignment = HorizontalAlignment.Left;
        generate.Click += GenerateImage_Click;
        aiControls.Children.Add(generate);
        controls.Children.Add(new Expander
        {
            Header = "AI 生图（可选）",
            IsExpanded = false,
            Content = aiControls,
            Margin = new Thickness(0, 8, 0, 8)
        });
        var next = IconButton("下一步：调整效果", "\uE72A");
        next.HorizontalAlignment = HorizontalAlignment.Stretch;
        next.Click += ContinueToLayout_Click;
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out var nextStyle) && nextStyle is Style accentNextStyle)
        {
            next.Style = accentNextStyle;
        }
        controls.Children.Add(next);
        var scroll = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(scroll, 1);
        body.Children.Add(scroll);
        Grid.SetRow(body, 2);
        StudioPage.Children.Add(body);
    }

    private void BuildLayoutPage()
    {
        LayoutPage.Margin = new Thickness(24, 18, 24, 24);
        LayoutPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        LayoutPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        LayoutPage.Children.Add(SimpleHeader("第 2 步：调整并保存", "预览最终效果，使用推荐值即可直接保存主题。"));

        var body = new Grid { ColumnSpacing = 24, Margin = new Thickness(0, 18, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        var mock = new Grid();
        mock.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        mock.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var sidebar = new Grid();
        sidebar.Children.Add(LayoutSidebarImage);
        sidebar.Children.Add(new Rectangle { Fill = SurfaceBrush(), Opacity = 0.60 });
        var sidebarUi = new StackPanel { Margin = new Thickness(16, 24, 16, 24), Spacing = 16 };
        sidebarUi.Children.Add(new TextBlock { Text = "Codex", FontWeight = FontWeights.SemiBold });
        sidebarUi.Children.Add(new Button { Content = "新建任务", HorizontalAlignment = HorizontalAlignment.Stretch });
        sidebarUi.Children.Add(SecondaryText("项目"));
        sidebarUi.Children.Add(new TextBlock { Text = "设计工作台" });
        sidebarUi.Children.Add(new TextBlock { Text = "最近任务" });
        sidebar.Children.Add(sidebarUi);
        mock.Children.Add(sidebar);
        var main = new Grid();
        main.Children.Add(LayoutMainImage);
        LayoutMainWash.Fill = SurfaceBrush();
        main.Children.Add(LayoutMainWash);
        var nativeUi = new StackPanel { Width = 430, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(48), Spacing = 14 };
        nativeUi.Children.Add(new TextBlock { Text = "开始一个新任务", FontSize = 30, FontWeight = FontWeights.SemiBold });
        nativeUi.Children.Add(SecondaryText("真实控件会保持在图片上层。"));
        nativeUi.Children.Add(new TextBox { PlaceholderText = "输入消息" });
        main.Children.Add(nativeUi);
        Grid.SetColumn(main, 1);
        mock.Children.Add(main);
        body.Children.Add(new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = CardStrokeBrush(), Background = CardBrush(), Child = mock });

        LayoutModeSelector.Items.Add(FullscreenLayoutItem);
        LayoutModeSelector.Items.Add(BannerLayoutItem);
        LayoutModeSelector.SelectionChanged += LayoutModeSelector_SelectionChanged;
        var controls = new StackPanel { Spacing = 6 };
        var reset = IconButton("恢复推荐值", "\uE777");
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Click += ResetLayout_Click;
        controls.Children.Add(reset);
        controls.Children.Add(SectionTitle("主页模式"));
        controls.Children.Add(LayoutModeSelector);
        controls.Children.Add(SectionTitle("主页"));
        AddSliderField(controls, "缩放", HomeZoomSlider);
        AddSliderField(controls, "水平落点", HomeXSlider);
        AddSliderField(controls, "垂直落点", HomeYSlider);
        AddSliderField(controls, "文字区遮罩", OverlaySlider);
        controls.Children.Add(SectionTitle("侧边栏"));
        AddSliderField(controls, "图片透明度", SidebarOpacitySlider);
        AddSliderField(controls, "垂直落点", SidebarYSlider);
        controls.Children.Add(SectionTitle("聊天页"));
        AddSliderField(controls, "图片透明度", ChatOpacitySlider);
        AddSliderField(controls, "水平落点", ChatXSlider);

        controls.Children.Add(SectionTitle("保存主题"));
        ThemeNameTextBox.TextChanged += ThemeMetadata_TextChanged;
        ThemeSlugTextBox.TextChanged += ThemeMetadata_TextChanged;
        AddField(controls, "主题名称", ThemeNameTextBox);

        var advanced = new StackPanel { Spacing = 8 };
        advanced.Children.Add(SecondaryText("一般不需要修改主题标识和主色。"));
        AddField(advanced, "主题标识", ThemeSlugTextBox);
        advanced.Children.Add(SectionTitle("主题主色"));
        AccentColorPicker.ColorChanged += AccentColorPicker_ColorChanged;
        advanced.Children.Add(AccentColorPicker);
        controls.Children.Add(new Expander
        {
            Header = "高级设置",
            IsExpanded = false,
            Content = advanced
        });

        var saveActions = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 12, 0, 8) };
        saveActions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        saveActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var back = IconButton("返回选择图片", "\uE72B");
        back.Click += BackToAssets_Click;
        saveActions.Children.Add(back);
        var save = IconButton("保存主题", "\uE74E");
        save.HorizontalAlignment = HorizontalAlignment.Stretch;
        save.Click += CreateTheme_Click;
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out var saveStyle) && saveStyle is Style accentSaveStyle)
        {
            save.Style = accentSaveStyle;
        }
        Grid.SetColumn(save, 1);
        saveActions.Children.Add(save);
        foreach (var slider in new[] { HomeZoomSlider, HomeXSlider, HomeYSlider, OverlaySlider, SidebarOpacitySlider, SidebarYSlider, ChatOpacitySlider, ChatXSlider }) slider.ValueChanged += LayoutSlider_ValueChanged;
        var scroll = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightHost = new Grid();
        rightHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        rightHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rightHost.Children.Add(scroll);
        Grid.SetRow(saveActions, 1);
        rightHost.Children.Add(saveActions);
        Grid.SetColumn(rightHost, 1);
        body.Children.Add(rightHost);
        Grid.SetRow(body, 1);
        LayoutPage.Children.Add(body);
    }

    private void BuildThemesPage()
    {
        ThemesPage.Margin = new Thickness(24, 18, 24, 24);
        ThemesPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ThemesPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var header = Header("主题库", string.Empty, out var refresh);
        ((StackPanel)((Grid)header).Children[0]).Children[1] = RuntimeStatusText;
        refresh.Click += RefreshThemes_Click;
        ThemesPage.Children.Add(header);

        var body = new Grid { ColumnSpacing = 16, Margin = new Thickness(0, 16, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 460 });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        var installedThemes = new Grid();
        installedThemes.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        installedThemes.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        installedThemes.Children.Add(SectionTitle("已安装主题"));
        ThemeList.SelectionChanged += ThemeList_SelectionChanged;
        ScrollViewer.SetVerticalScrollBarVisibility(ThemeList, ScrollBarVisibility.Auto);
        Grid.SetRow(ThemeList, 1);
        installedThemes.Children.Add(ThemeList);
        body.Children.Add(installedThemes);

        var previewHost = new Grid();
        previewHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        previewHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        ThemePreviewSelector.Items.Add(ThemeHomePreviewItem);
        ThemePreviewSelector.Items.Add(ThemeChatPreviewItem);
        ThemePreviewSelector.SelectionChanged += ThemePreviewSelector_SelectionChanged;
        ThemePreviewSelector.SelectedItem = ThemeHomePreviewItem;
        previewHost.Children.Add(ThemePreviewSelector);
        var preview = BuildInstalledThemePreview();
        Grid.SetRow(preview, 1);
        previewHost.Children.Add(preview);
        Grid.SetColumn(previewHost, 1);
        body.Children.Add(previewHost);

        var actions = new StackPanel { Spacing = 10 };
        actions.Children.Add(SectionTitle("所选主题"));
        actions.Children.Add(SelectedThemeTitleText);
        actions.Children.Add(SelectedThemeMetaText);
        actions.Children.Add(SectionTitle("主页布局"));
        ThemeApplyLayoutSelector.Items.Add(ThemeFullscreenLayoutItem);
        ThemeApplyLayoutSelector.Items.Add(ThemeBannerLayoutItem);
        ThemeApplyLayoutSelector.SelectionChanged += ThemeApplyLayoutSelector_SelectionChanged;
        ThemeApplyLayoutSelector.SelectedItem = ThemeFullscreenLayoutItem;
        actions.Children.Add(ThemeApplyLayoutSelector);
        ApplySelectedThemeButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        ApplySelectedThemeButton.Style = Application.Current.Resources["AccentButtonStyle"] as Style;
        ApplySelectedThemeButton.Click += ApplySelectedTheme_Click;
        actions.Children.Add(ApplySelectedThemeButton);
        var createNew = IconButton("制作新主题", "\uE8B7"); createNew.HorizontalAlignment = HorizontalAlignment.Stretch; createNew.Click += StartCreatingTheme_Click; actions.Children.Add(createNew);
        var edit = IconButton("继续修改主题", "\uE70F"); edit.HorizontalAlignment = HorizontalAlignment.Stretch; edit.Click += EditSelectedTheme_Click; actions.Children.Add(edit);
        var restore = IconButton("恢复官方外观", "\uE777"); restore.Click += RestoreSkin_Click; actions.Children.Add(restore);
        var open = IconButton("打开主题目录", "\uED25"); open.Click += OpenThemeFolder_Click; actions.Children.Add(open);
        Grid.SetColumn(actions, 2);
        body.Children.Add(actions);
        Grid.SetRow(body, 1);
        ThemesPage.Children.Add(body);
    }

    private FrameworkElement BuildInstalledThemePreview()
    {
        var shell = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var sidebar = new Grid();
        sidebar.Children.Add(ThemeSidebarPreviewImage);
        ThemeSidebarPreviewWash.Fill = SurfaceBrush();
        ThemeSidebarPreviewWash.Opacity = 0.68;
        sidebar.Children.Add(ThemeSidebarPreviewWash);
        var sidebarUi = new StackPanel { Margin = new Thickness(14, 20, 14, 18), Spacing = 12 };
        sidebarUi.Children.Add(new TextBlock { Text = "Codex", FontWeight = FontWeights.SemiBold });
        sidebarUi.Children.Add(new Button { Content = "新建任务", HorizontalAlignment = HorizontalAlignment.Stretch });
        sidebarUi.Children.Add(SecondaryText("项目"));
        sidebarUi.Children.Add(new TextBlock { Text = "我的项目" });
        sidebarUi.Children.Add(SecondaryText("最近任务"));
        sidebarUi.Children.Add(new TextBlock { Text = "设计新皮肤" });
        sidebar.Children.Add(sidebarUi);
        shell.Children.Add(sidebar);

        var main = new Grid();
        main.Children.Add(ThemeMainPreviewImage);
        ThemeMainPreviewWash.Fill = SurfaceBrush();
        ThemeMainPreviewWash.Opacity = 0.44;
        main.Children.Add(ThemeMainPreviewWash);

        ThemeHomePreviewUi.Width = 350;
        ThemeHomePreviewUi.HorizontalAlignment = HorizontalAlignment.Left;
        ThemeHomePreviewUi.VerticalAlignment = VerticalAlignment.Center;
        ThemeHomePreviewUi.Margin = new Thickness(34);
        ThemeHomePreviewUi.Children.Add(new TextBlock { Text = "开始一个新任务", FontSize = 26, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        ThemeHomePreviewUi.Children.Add(SecondaryText("所选图片会作为真实控件背后的皮肤。"));
        var suggestions = new Grid { ColumnSpacing = 8 };
        suggestions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        suggestions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        suggestions.Children.Add(new Button { Content = "创建", HorizontalAlignment = HorizontalAlignment.Stretch });
        var review = new Button { Content = "审查", HorizontalAlignment = HorizontalAlignment.Stretch }; Grid.SetColumn(review, 1); suggestions.Children.Add(review);
        ThemeHomePreviewUi.Children.Add(suggestions);
        ThemeHomePreviewUi.Children.Add(new TextBox { PlaceholderText = "输入消息" });
        main.Children.Add(ThemeHomePreviewUi);

        ThemeChatPreviewUi.Width = 390;
        ThemeChatPreviewUi.HorizontalAlignment = HorizontalAlignment.Center;
        ThemeChatPreviewUi.VerticalAlignment = VerticalAlignment.Center;
        ThemeChatPreviewUi.Children.Add(new Border { Background = CardBrush(), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "帮我把这个想法做得更好。", TextWrapping = TextWrapping.Wrap } });
        ThemeChatPreviewUi.Children.Add(new Border { Background = SurfaceBrush(), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Right, Child = new TextBlock { Text = "我会先整理结构，再给出清晰的实现。", TextWrapping = TextWrapping.Wrap } });
        ThemeChatPreviewUi.Children.Add(new TextBox { PlaceholderText = "继续对话" });
        main.Children.Add(ThemeChatPreviewUi);
        Grid.SetColumn(main, 1);
        shell.Children.Add(main);

        return new Border { Height = 500, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = CardStrokeBrush(), Background = CardBrush(), Child = shell };
    }

    private void BuildSettingsPage()
    {
        var content = new StackPanel { Margin = new Thickness(24, 18, 24, 32), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left, Spacing = 8 };
        content.Children.Add(SimpleHeader("设置", "普通换肤无需修改这里。只有使用 AI 生图或更改运行目录时才需要展开设置。"));
        content.Children.Add(new InfoBar
        {
            IsOpen = true,
            IsClosable = false,
            Severity = InfoBarSeverity.Informational,
            Title = "普通换肤无需修改这里",
            Message = "直接返回首页选择主题，或进入制作主题上传图片即可。"
        });

        var imageApi = new StackPanel { Spacing = 8 };
        imageApi.Children.Add(new InfoBar
        {
            IsOpen = true,
            IsClosable = false,
            Severity = InfoBarSeverity.Warning,
            Title = "API 密钥",
            Message = "只使用已轮换的新密钥，并建议存入 Windows 凭据库。"
        });
        AddField(imageApi, "Base URL", ApiBaseUrlTextBox);
        AddField(imageApi, "模型", ApiModelTextBox);
        AddField(imageApi, "API 密钥", ApiKeyPasswordBox);
        imageApi.Children.Add(RememberApiKeyCheckBox);
        QualityComboBox.Items.Add(ComboItem("自动", "auto"));
        QualityComboBox.Items.Add(ComboItem("高", "high"));
        QualityComboBox.Items.Add(ComboItem("中", "medium"));
        QualityComboBox.Items.Add(ComboItem("低", "low"));
        QualityComboBox.SelectedIndex = 0;
        AddField(imageApi, "质量", QualityComboBox);
        content.Children.Add(new Expander
        {
            Header = "AI 生图（可选）",
            IsExpanded = false,
            Content = imageApi,
            Margin = new Thickness(0, 8, 0, 0)
        });

        var runtime = new StackPanel { Spacing = 8 };
        runtime.Children.Add(SecondaryText("目录和端口已自动配置，只有检测不到 AutoSkin 时才需要修改。"));
        var pathGrid = new Grid { ColumnSpacing = 8 };
        pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pathGrid.Children.Add(AutoSkinRootTextBox);
        var browse = new Button { Content = new FontIcon { Glyph = "\uED25" } };
        ToolTipService.SetToolTip(browse, "选择 AutoSkin 目录");
        AutomationProperties.SetName(browse, "选择 AutoSkin 目录");
        browse.Click += BrowseAutoSkinRoot_Click;
        Grid.SetColumn(browse, 1);
        pathGrid.Children.Add(browse);
        AddField(runtime, "技能目录", pathGrid);
        AddField(runtime, "本地端口", PortNumberBox);
        content.Children.Add(new Expander
        {
            Header = "高级运行设置",
            IsExpanded = false,
            Content = runtime
        });
        var save = IconButton("保存设置", "\uE74E"); save.Margin = new Thickness(0, 16, 0, 0); save.Click += SaveSettings_Click; content.Children.Add(save);
        SettingsPage.Content = content;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (_isLoaded) return;
        _settings = await _settingsService.LoadAsync();
        LoadSettingsIntoControls();
        LoadLocalExamples();
        TargetSelector.SelectedItem = HomeTargetItem;
        LayoutModeSelector.SelectedItem = FullscreenLayoutItem;
        AccentColorPicker.Color = Color.FromArgb(255, 58, 141, 145);
        _isLoaded = true;
        await UpdateTargetUiAsync();
        await UpdateLayoutPreviewAsync();
        await RefreshThemesAndStatusAsync();
    }

    private void LoadSettingsIntoControls()
    {
        ApiBaseUrlTextBox.Text = _settings.BaseUrl;
        ApiModelTextBox.Text = _settings.Model;
        ApiKeyPasswordBox.Password = _settingsService.ReadApiKey() ?? string.Empty;
        RememberApiKeyCheckBox.IsChecked = _settings.RememberApiKey;
        AutoSkinRootTextBox.Text = _settings.AutoSkinRoot;
        PortNumberBox.Value = _settings.Port;
        QualityComboBox.SelectedIndex = _settings.Quality switch { "high" => 1, "medium" => 2, "low" => 3, _ => 0 };
    }

    private void LoadLocalExamples()
    {
        var theme = IOPath.Combine(_settings.AutoSkinRoot, "themes-private", "ivory-veil");
        var home = IOPath.Combine(theme, "home-dynamic-v3.png");
        var chat = IOPath.Combine(theme, "chat-seated-v3.png");
        if (File.Exists(home)) _draft.HomeImagePath = home;
        if (File.Exists(chat)) { _draft.ChatImagePath = chat; _draft.SidebarImagePath = chat; }
    }

    private void ShellNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItemContainer as NavigationViewItem)?.Tag?.ToString() ?? "home";
        HomePage.Visibility = tag == "home" ? Visibility.Visible : Visibility.Collapsed;
        StudioPage.Visibility = tag == "studio" ? Visibility.Visible : Visibility.Collapsed;
        LayoutPage.Visibility = tag == "layout" ? Visibility.Visible : Visibility.Collapsed;
        ThemesPage.Visibility = tag == "themes" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = tag == "settings" ? Visibility.Visible : Visibility.Collapsed;
        if (tag is "home" or "themes") _ = RefreshThemesAndStatusAsync();
    }

    private async void TargetSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is string tag && Enum.TryParse(tag, out SkinTarget target)) { _currentTarget = target; await UpdateTargetUiAsync(); }
    }

    private async Task UpdateTargetUiAsync()
    {
        var definition = SkinTargetCatalog.Get(_currentTarget);
        TargetNameText.Text = definition.DisplayName + "图片";
        TargetSpecText.Text = definition.Size;
        TargetHintText.Text = definition.AspectHint;
        PreviewBadgeText.Text = definition.DisplayName + "预览";
        var path = _draft.GetImage(_currentTarget);
        CurrentImagePathText.Text = string.IsNullOrWhiteSpace(path) ? "未选择" : path;
        EmptyPreviewState.Visibility = string.IsNullOrWhiteSpace(path) ? Visibility.Visible : Visibility.Collapsed;
        CropImageButton.IsEnabled = !string.IsNullOrWhiteSpace(path) && File.Exists(path);
        await ImageLoader.SetSourceAsync(TargetPreviewImage, path);
        TargetPreviewViewport.Width = _currentTarget == SkinTarget.Sidebar ? 600 : 900;
        TargetPreviewViewport.Height = _currentTarget == SkinTarget.Sidebar ? 900 : 600;
    }

    private async void UploadImage_Click(object sender, RoutedEventArgs e)
    {
        var path = await PickerService.PickImageAsync(App.MainWindow); if (path is null) return;
        var croppedPath = await ImageCropWindow.ShowAsync(path, _currentTarget);
        if (croppedPath is null) return;
        _draft.SetImage(_currentTarget, croppedPath); await UpdateTargetUiAsync(); await UpdateLayoutPreviewAsync();
    }

    private async void CropImage_Click(object sender, RoutedEventArgs e)
    {
        var path = _draft.GetImage(_currentTarget);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        var croppedPath = await ImageCropWindow.ShowAsync(path, _currentTarget);
        if (croppedPath is null) return;
        _draft.SetImage(_currentTarget, croppedPath);
        await UpdateTargetUiAsync();
        await UpdateLayoutPreviewAsync();
    }

    private void GenerateImage_Click(object sender, RoutedEventArgs e)
    {
        CaptureSettingsFromControls();
        var apiKey = ApiKeyPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(apiKey)) { ShowInfo("需要 API 密钥", "请先在设置页填写新的 API 密钥。", InfoBarSeverity.Warning); ShellNavigation.SelectedItem = SettingsNavItem; return; }
        var reference = UseReferenceCheckBox.IsChecked == true ? _draft.GetImage(_currentTarget) : null;
        var window = new GenerationPreviewWindow(_imageService, _settings, apiKey, _currentTarget, PromptTextBox.Text, reference);
        window.Accepted += async (_, path) => { _draft.SetImage(_currentTarget, path); await UpdateTargetUiAsync(); await UpdateLayoutPreviewAsync(); };
        window.Activate(); _ = window.GenerateAsync();
    }

    private async void ClearImage_Click(object sender, RoutedEventArgs e)
    {
        if (_currentTarget == SkinTarget.Home) _draft.HomeImagePath = null; else if (_currentTarget == SkinTarget.Sidebar) _draft.SidebarImagePath = null; else _draft.ChatImagePath = null;
        await UpdateTargetUiAsync(); await UpdateLayoutPreviewAsync();
    }

    private void ContinueToLayout_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_draft.HomeImagePath))
        {
            ShowInfo("还差一步", "请先为主页选择一张图片。", InfoBarSeverity.Warning);
            return;
        }
        ShellNavigation.SelectedItem = LayoutNavItem;
    }

    private void BackToAssets_Click(object sender, RoutedEventArgs e) =>
        ShellNavigation.SelectedItem = StudioNavItem;

    private void ResetLayout_Click(object sender, RoutedEventArgs e)
    {
        LayoutModeSelector.SelectedItem = FullscreenLayoutItem;
        HomeZoomSlider.Value = 100;
        HomeXSlider.Value = 70;
        HomeYSlider.Value = 20;
        OverlaySlider.Value = 65;
        SidebarOpacitySlider.Value = 18;
        SidebarYSlider.Value = 35;
        ChatOpacitySlider.Value = 8;
        ChatXSlider.Value = 65;
        AccentColorPicker.Color = Color.FromArgb(255, 58, 141, 145);
        ShowInfo("已恢复推荐值", "布局参数已恢复，可以继续微调或直接保存。", InfoBarSeverity.Success);
    }

    private void ThemeMetadata_TextChanged(object sender, TextChangedEventArgs e) { if (_isLoaded) { CaptureDraftMetadata(); UpdateDraftSummary(); } }
    private void LayoutModeSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) { if (sender.SelectedItem?.Tag is string layout) { _draft.LayoutMode = layout; UpdateDraftSummary(); } }
    private async void LayoutSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) { if (_isLoaded) { CaptureLayoutControls(); await UpdateLayoutPreviewAsync(); } }
    private void AccentColorPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args) { if (_isLoaded) { _draft.AccentMid = ToRgbHex(args.NewColor); _draft.AccentDark = Darken(args.NewColor, 0.72); } }
    private async Task UpdateLayoutPreviewAsync() { await ImageLoader.SetSourceAsync(LayoutSidebarImage, _draft.SidebarImagePath); await ImageLoader.SetSourceAsync(LayoutMainImage, _draft.HomeImagePath); LayoutSidebarImage.Opacity = _draft.SidebarOpacity / 100d; LayoutMainWash.Opacity = _draft.OverlayStrength / 100d * 0.72; }

    private async void CreateTheme_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CaptureDraftMetadata();
            CaptureLayoutControls();
            CaptureSettingsFromControls();
            var saved = await _themeService.CreateNewThemeAsync(_draft, _settings);
            _draft.Slug = saved.Slug;
            _draft.Name = saved.DisplayName;
            _draft.Brand = saved.DisplayName;
            ThemeSlugTextBox.Text = saved.Slug;
            ThemeNameTextBox.Text = saved.DisplayName;

            var validation = await _themeService.ValidateThemesAsync(_settings);
            if (validation.ExitCode != 0 || validation.Combined.Contains("REJECTED", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(validation.Combined);
            ShowInfo("已保存为新主题", $"“{saved.DisplayName}”已添加到主题库，可以继续保存更多主题。", InfoBarSeverity.Success);
            await RefreshThemesAndStatusAsync(saved.Slug);
            ShellNavigation.SelectedItem = ThemesNavItem;
        }
        catch (Exception ex)
        {
            ShowInfo("主题保存失败", ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void ApplyTheme_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CaptureDraftMetadata();
            CaptureLayoutControls();
            CaptureSettingsFromControls();
            var saved = await _themeService.CreateNewThemeAsync(_draft, _settings);
            var validation = await _themeService.ValidateThemesAsync(_settings);
            if (validation.ExitCode != 0 || validation.Combined.Contains("REJECTED", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(validation.Combined);
            var result = await _themeService.ApplyAndVerifyAsync(saved.Slug, _draft.LayoutMode, _settings);
            if (!result.IsApplied) throw new InvalidOperationException(result.Message);
            ShowInfo("已应用到 Codex 桌面端", $"{saved.DisplayName} · {_draft.LayoutMode}", InfoBarSeverity.Success);
            await RefreshThemesAndStatusAsync(saved.Slug);
        }
        catch (Exception ex)
        {
            ShowInfo("应用失败", ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void RestoreSkin_Click(object sender, RoutedEventArgs e)
    {
        var confirmation = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "恢复官方外观？",
            Content = "这会移除当前 Codex 的装饰皮肤，但不会删除你保存的主题。",
            PrimaryButtonText = "恢复官方外观",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };
        if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;
        try { CaptureSettingsFromControls(); var result = await _themeService.RestoreAsync(_settings); if (result.ExitCode != 0) throw new InvalidOperationException(result.Combined); ShowInfo("已恢复", "当前 Codex 已移除装饰皮肤。", InfoBarSeverity.Success); await RefreshThemesAndStatusAsync(); }
        catch (Exception ex) { ShowInfo("恢复失败", ex.Message, InfoBarSeverity.Error); }
    }

    private async void RefreshThemes_Click(object sender, RoutedEventArgs e) => await RefreshThemesAndStatusAsync();
    private async void RefreshStatus_Click(object sender, RoutedEventArgs e) => await RefreshThemesAndStatusAsync();
    private async Task RefreshThemesAndStatusAsync(string? preferredTheme = null)
    {
        var selectedName = preferredTheme ?? _selectedTheme?.Name;
        var themes = await _themeService.LoadThemesAsync(_settings);
        ThemeList.ItemsSource = null;
        ThemeList.Items.Clear();
        foreach (var theme in themes)
        {
            ThemeList.Items.Add(await CreateThemeListItemAsync(theme));
        }
        var selectedItem = ThemeList.Items.OfType<ListViewItem>().FirstOrDefault(item => (item.Tag as InstalledTheme)?.Name == selectedName)
            ?? ThemeList.Items.OfType<ListViewItem>().FirstOrDefault(item => (item.Tag as InstalledTheme)?.Name == _draft.Slug)
            ?? ThemeList.Items.OfType<ListViewItem>().FirstOrDefault();
        ThemeList.SelectedItem = selectedItem;
        var status = await _themeService.GetStatusAsync(_settings);
        RuntimeStatusText.Text = status.Message;
        UpdateHomeStatus(status, themes.Count);
        UpdateDraftSummary();
    }
    private void UpdateDraftSummary() => DraftThemeSummaryText.Text = $"{_draft.Name}\n{_draft.Slug}\n模式：{_draft.LayoutMode}\n主页：{FileNameOrMissing(_draft.HomeImagePath)}\n侧栏：{FileNameOrMissing(_draft.SidebarImagePath)}\n聊天：{FileNameOrMissing(_draft.ChatImagePath)}";
    private void OpenThemeFolder_Click(object sender, RoutedEventArgs e) { var directory = _selectedTheme?.DirectoryPath ?? IOPath.Combine(_settings.AutoSkinRoot, "themes-private"); Directory.CreateDirectory(directory); Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true }); }
    private async void BrowseAutoSkinRoot_Click(object sender, RoutedEventArgs e) { var path = await PickerService.PickFolderAsync(App.MainWindow); if (path is not null) AutoSkinRootTextBox.Text = path; }

    private async void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        try { CaptureSettingsFromControls(); await _settingsService.SaveAsync(_settings, ApiKeyPasswordBox.Password); ShowInfo("设置已保存", _settings.RememberApiKey ? "API 密钥已存入 Windows 凭据库。" : "API 密钥仅保留在当前窗口中。", InfoBarSeverity.Success); }
        catch (Exception ex) { ShowInfo("保存失败", ex.Message, InfoBarSeverity.Error); }
    }

    private void CaptureSettingsFromControls() { _settings.BaseUrl = ApiBaseUrlTextBox.Text.Trim(); _settings.Model = ApiModelTextBox.Text.Trim(); _settings.RememberApiKey = RememberApiKeyCheckBox.IsChecked == true; _settings.AutoSkinRoot = AutoSkinRootTextBox.Text.Trim(); _settings.Port = (int)(double.IsNaN(PortNumberBox.Value) ? 9335 : PortNumberBox.Value); _settings.Quality = (QualityComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto"; }
    private void CaptureDraftMetadata() { _draft.Name = string.IsNullOrWhiteSpace(ThemeNameTextBox.Text) ? "我的新皮肤" : ThemeNameTextBox.Text.Trim(); _draft.Slug = ThemeSlugTextBox.Text.Trim(); _draft.Brand = _draft.Name; _draft.Edition = "Private Studio Edition"; _draft.Signature = "Codex Skin Studio"; }
    private void CaptureLayoutControls() { _draft.HomeZoom = HomeZoomSlider.Value; _draft.HomeX = HomeXSlider.Value; _draft.HomeY = HomeYSlider.Value; _draft.OverlayStrength = OverlaySlider.Value; _draft.SidebarOpacity = SidebarOpacitySlider.Value; _draft.SidebarY = SidebarYSlider.Value; _draft.ChatOpacity = ChatOpacitySlider.Value; _draft.ChatX = ChatXSlider.Value; }
    private void ShowInfo(string title, string message, InfoBarSeverity severity) { GlobalInfoBar.Title = title; GlobalInfoBar.Message = message; GlobalInfoBar.Severity = severity; GlobalInfoBar.IsOpen = true; }

    private static NavigationViewItem NavItem(string text, string tag, string glyph) => new() { Content = text, Tag = tag, Icon = new FontIcon { Glyph = glyph } };
    private static SelectorBarItem SelectorItem(string text, string tag, string glyph) => new() { Text = text, Tag = tag, Icon = new FontIcon { Glyph = glyph } };
    private static Slider NewSlider(double min, double max, double value) => new() { Minimum = min, Maximum = max, Value = value };
    private static TextBlock PageTitle(string text) => new() { Text = text, FontSize = 28, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private static TextBlock SectionTitle(string text) => new() { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) };
    private static TextBlock SecondaryText(string text = "") => new() { Text = text, Opacity = 0.72, TextWrapping = TextWrapping.Wrap };
    private static UIElement SimpleHeader(string title, string subtitle) { var stack = new StackPanel { Spacing = 4 }; stack.Children.Add(PageTitle(title)); stack.Children.Add(SecondaryText(subtitle)); return stack; }
    private static UIElement Header(string title, string subtitle, out Button refresh)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(SimpleHeader(title, subtitle));
        refresh = new Button { Content = new FontIcon { Glyph = "\uE72C" } };
        ToolTipService.SetToolTip(refresh, "刷新");
        AutomationProperties.SetName(refresh, "刷新");
        Grid.SetColumn(refresh, 1);
        grid.Children.Add(refresh);
        return grid;
    }
    private static void AddField(StackPanel panel, string label, UIElement control) { panel.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) }); panel.Children.Add(control); }
    private static void AddSliderField(StackPanel panel, string label, Slider slider)
    {
        var header = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold });
        var value = new TextBlock { Text = $"{slider.Value:0}%", Opacity = 0.72 };
        Grid.SetColumn(value, 1);
        header.Children.Add(value);
        slider.ValueChanged += (_, args) => value.Text = $"{args.NewValue:0}%";
        AutomationProperties.SetName(slider, label);
        panel.Children.Add(header);
        panel.Children.Add(slider);
    }
    private static AppBarButton Command(string label, string glyph, RoutedEventHandler handler) { var button = new AppBarButton { Label = label, Icon = new FontIcon { Glyph = glyph } }; button.Click += handler; return button; }
    private static Button IconButton(string label, string glyph)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new FontIcon { Glyph = glyph });
        stack.Children.Add(new TextBlock { Text = label });
        var button = new Button { Content = stack };
        AutomationProperties.SetName(button, label);
        return button;
    }
    private static ComboBoxItem ComboItem(string text, string tag) => new() { Content = text, Tag = tag };
    private async void ThemeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedTheme = (ThemeList.SelectedItem as ListViewItem)?.Tag as InstalledTheme;
        await UpdateInstalledThemePreviewAsync();
    }

    private async void ThemePreviewSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_selectedTheme is not null) await UpdateInstalledThemePreviewAsync();
    }

    private async void ThemeApplyLayoutSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_selectedTheme is not null && ThemePreviewSelector.SelectedItem == ThemeHomePreviewItem) await UpdateInstalledThemePreviewAsync();
    }

    private async Task UpdateInstalledThemePreviewAsync()
    {
        if (_selectedTheme is null)
        {
            SelectedThemeTitleText.Text = "尚未选择主题";
            SelectedThemeMetaText.Text = "从左侧选择一个主题即可预览。";
            ApplySelectedThemeButton.IsEnabled = false;
            ThemeSidebarPreviewImage.Source = null;
            ThemeMainPreviewImage.Source = null;
            return;
        }

        var showChat = ThemePreviewSelector.SelectedItem == ThemeChatPreviewItem;
        var showBanner = !showChat && ThemeApplyLayoutSelector.SelectedItem == ThemeBannerLayoutItem;
        SelectedThemeTitleText.Text = _selectedTheme.DisplayName;
        SelectedThemeMetaText.Text = $"{_selectedTheme.Name}\n{_selectedTheme.SourceLabel}\n主页、侧边栏、聊天页素材已就绪";
        ApplySelectedThemeButton.IsEnabled = true;
        ThemeHomePreviewUi.Visibility = showChat ? Visibility.Collapsed : Visibility.Visible;
        ThemeChatPreviewUi.Visibility = showChat ? Visibility.Visible : Visibility.Collapsed;
        ThemeHomePreviewUi.VerticalAlignment = showBanner ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        ThemeHomePreviewUi.Margin = showBanner ? new Thickness(34, 220, 34, 34) : new Thickness(34);
        await ImageLoader.SetSourceAsync(ThemeSidebarPreviewImage, _selectedTheme.SidebarImagePath);
        await ImageLoader.SetSourceAsync(ThemeMainPreviewImage, showChat ? _selectedTheme.ChatImagePath : _selectedTheme.HomeImagePath);
        ThemeMainPreviewImage.VerticalAlignment = showBanner ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        ThemeMainPreviewImage.Height = showBanner ? 210 : double.NaN;
        ThemeSidebarPreviewImage.Opacity = Math.Clamp(GetTokenDouble(_selectedTheme, "--dream-sidebar-art-opacity", 0.18), 0.06, 0.42);
        ThemeMainPreviewImage.Opacity = showChat
            ? Math.Clamp(GetTokenDouble(_selectedTheme, "--dream-chat-art-opacity", 0.10) * 5.5, 0.28, 0.72)
            : 1;
        ThemeMainPreviewWash.Opacity = showChat ? 0.54 : 0.34;
    }

    private async void ApplySelectedTheme_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedTheme is null) return;
        var acquiredApplyGate = false;
        try
        {
            CaptureSettingsFromControls();
            var layout = (ThemeApplyLayoutSelector.SelectedItem?.Tag as string) ?? "fullscreen";
            var layoutLabel = layout == "fullscreen" ? "全屏" : "横幅";
            var confirmation = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"应用“{_selectedTheme.DisplayName}”？",
                Content = $"将使用{layoutLabel}布局。检测到正在运行的 Codex 时会直接切换，不会关闭窗口；仅在无法连接时才会尝试重新启动。",
                PrimaryButtonText = "应用主题",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary
            };
            if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;

            acquiredApplyGate = await _applyGate.WaitAsync(0);
            if (!acquiredApplyGate)
            {
                ShowInfo("正在应用", "请等待当前主题切换完成。", InfoBarSeverity.Informational);
                return;
            }
            ApplySelectedThemeButton.IsEnabled = false;
            var validation = await _themeService.ValidateThemesAsync(_settings);
            if (validation.ExitCode != 0 || validation.Combined.Contains("REJECTED", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(validation.Combined);
            ShowInfo("正在应用", $"正在切换“{_selectedTheme.DisplayName}”，完成后会进行实际状态校验。", InfoBarSeverity.Informational);
            var result = await _themeService.ApplyAndVerifyAsync(_selectedTheme.Name, layout, _settings);
            if (!result.IsApplied) throw new InvalidOperationException(result.Message);
            ShowInfo("已应用到 Codex 桌面端", $"{_selectedTheme.DisplayName} · {layoutLabel}", InfoBarSeverity.Success);
            await RefreshThemesAndStatusAsync(_selectedTheme.Name);
        }
        catch (Exception ex)
        {
            ShowInfo("应用失败", ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            if (acquiredApplyGate) _applyGate.Release();
            ApplySelectedThemeButton.IsEnabled = _selectedTheme is not null;
        }
    }

    private async void EditSelectedTheme_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedTheme is null) return;
        _draft.Name = _selectedTheme.DisplayName;
        _draft.Slug = _selectedTheme.Name;
        _draft.HomeImagePath = _selectedTheme.HomeImagePath;
        _draft.SidebarImagePath = _selectedTheme.SidebarImagePath;
        _draft.ChatImagePath = _selectedTheme.ChatImagePath;
        ThemeNameTextBox.Text = _draft.Name;
        ThemeSlugTextBox.Text = _draft.Slug;
        await UpdateTargetUiAsync();
        await UpdateLayoutPreviewAsync();
        ShellNavigation.SelectedItem = StudioNavItem;
        ShowInfo("已载入工作台", $"现在可以继续修改“{_selectedTheme.DisplayName}”。", InfoBarSeverity.Informational);
    }

    private static async Task<ListViewItem> CreateThemeListItemAsync(InstalledTheme theme)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var thumbnail = new Image { Width = 64, Height = 48, Stretch = Stretch.UniformToFill };
        await ImageLoader.SetSourceAsync(thumbnail, theme.HomeImagePath);
        row.Children.Add(new Border { Width = 64, Height = 48, CornerRadius = new CornerRadius(5), Background = CardBrush(), Child = thumbnail });
        var copy = new StackPanel { Spacing = 2 };
        copy.Children.Add(new TextBlock { Text = theme.DisplayName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        copy.Children.Add(SecondaryText(theme.SourceLabel));
        copy.Children.Add(new TextBlock { Text = theme.Name, FontSize = 11, Opacity = 0.58, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        return new ListViewItem { Content = row, Tag = theme, Padding = new Thickness(8), HorizontalContentAlignment = HorizontalAlignment.Stretch };
    }

    private static double GetTokenDouble(InstalledTheme theme, string key, double fallback) =>
        theme.Tokens.TryGetValue(key, out var value) && double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    private static Brush ResourceBrush(string key, Color fallback) => Application.Current.Resources.TryGetValue(key, out var value) && value is Brush brush ? brush : new SolidColorBrush(fallback);
    private static Brush CardBrush() => ResourceBrush("CardBackgroundFillColorDefaultBrush", Microsoft.UI.Colors.White);
    private static Brush CardStrokeBrush() => ResourceBrush("CardStrokeColorDefaultBrush", Microsoft.UI.Colors.LightGray);
    private static Brush SurfaceBrush() => ResourceBrush("SolidBackgroundFillColorBaseBrush", Microsoft.UI.Colors.White);
    private static Brush AccentBrush() => ResourceBrush("AccentFillColorDefaultBrush", Microsoft.UI.Colors.Teal);
    private static string FileNameOrMissing(string? path) => string.IsNullOrWhiteSpace(path) ? "未设置" : IOPath.GetFileName(path);
    private static string ToRgbHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    private static string Darken(Color color, double factor) => $"#{(byte)(color.R * factor):X2}{(byte)(color.G * factor):X2}{(byte)(color.B * factor):X2}";
}
