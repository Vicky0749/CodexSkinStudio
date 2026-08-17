using CodexSkinStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CodexSkinStudio;

public sealed partial class MainPage
{
    private readonly NavigationViewItem HomeNavItem = NavItem("首页", "home", "\uE80F");
    private readonly Grid HomePage = new();
    private readonly InfoBar HomeRuntimeInfoBar = new()
    {
        IsOpen = true,
        IsClosable = false,
        Title = "正在检查 Codex 状态",
        Message = "这不会影响你浏览或制作主题。",
        Severity = InfoBarSeverity.Informational
    };
    private readonly TextBlock HomeThemeCountText = SecondaryText("正在读取本地主题...");

    private void BuildHomePage()
    {
        HomePage.Margin = new Thickness(24, 18, 24, 24);

        var content = new StackPanel
        {
            Spacing = 18,
            MaxWidth = 980,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        content.Children.Add(SimpleHeader(
            "开始使用",
            "选择一个现有主题直接换肤，或用自己的图片制作新主题。"));
        content.Children.Add(HomeRuntimeInfoBar);

        var actions = new Grid { ColumnSpacing = 16 };
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var browseThemes = CreateHomeActionButton(
            "\uE790",
            "选择现有主题",
            "浏览本地主题，预览后只需一次确认即可应用。",
            BrowseThemes_Click,
            true);
        actions.Children.Add(browseThemes);

        var createTheme = CreateHomeActionButton(
            "\uE8B7",
            "用图片制作主题",
            "上传主页图片，跟随两个步骤完成制作。",
            StartCreatingTheme_Click,
            false);
        Grid.SetColumn(createTheme, 1);
        actions.Children.Add(createTheme);
        content.Children.Add(actions);

        var localThemes = new StackPanel { Spacing = 4 };
        localThemes.Children.Add(SectionTitle("本地主题"));
        localThemes.Children.Add(HomeThemeCountText);
        content.Children.Add(localThemes);

        content.Children.Add(SectionTitle("三步完成换肤"));
        var steps = new Grid { ColumnSpacing = 12 };
        for (var index = 0; index < 3; index++)
        {
            steps.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        AddHomeStep(steps, 0, "1", "选择", "从主题库挑选，或上传自己的图片。");
        AddHomeStep(steps, 1, "2", "预览", "先查看效果，再决定是否应用。");
        AddHomeStep(steps, 2, "3", "应用", "确认后自动切换，随时可恢复。");
        content.Children.Add(steps);

        HomePage.Children.Add(new ScrollViewer
        {
            Content = content,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        });
    }

    private static Button CreateHomeActionButton(
        string glyph,
        string title,
        string description,
        RoutedEventHandler handler,
        bool accent)
    {
        var copy = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        copy.Children.Add(new FontIcon
        {
            Glyph = glyph,
            FontSize = 28,
            HorizontalAlignment = HorizontalAlignment.Left
        });
        copy.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        copy.Children.Add(new TextBlock
        {
            Text = description,
            Opacity = 0.78,
            TextWrapping = TextWrapping.Wrap
        });

        var button = new Button
        {
            Content = copy,
            MinHeight = 164,
            Padding = new Thickness(20),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        if (accent &&
            Application.Current.Resources.TryGetValue("AccentButtonStyle", out var style) &&
            style is Style accentStyle)
        {
            button.Style = accentStyle;
        }
        AutomationProperties.SetName(button, title);
        button.Click += handler;
        return button;
    }

    private static void AddHomeStep(
        Grid host,
        int column,
        string number,
        string title,
        string description)
    {
        var row = new StackPanel { Spacing = 5 };
        row.Children.Add(new TextBlock
        {
            Text = $"{number}. {title}",
            FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        row.Children.Add(new TextBlock
        {
            Text = description,
            Opacity = 0.72,
            TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(row, column);
        host.Children.Add(row);
    }

    private void BrowseThemes_Click(object sender, RoutedEventArgs e) =>
        ShellNavigation.SelectedItem = ThemesNavItem;

    private void StartCreatingTheme_Click(object sender, RoutedEventArgs e) =>
        ShellNavigation.SelectedItem = StudioNavItem;

    private void UpdateHomeStatus(SkinRuntimeStatus status, int themeCount)
    {
        var connected = status.IsListening && status.InjectorAlive;
        HomeRuntimeInfoBar.Title = connected ? "Codex 已连接" : "尚未连接 Codex";
        HomeRuntimeInfoBar.Message = connected
            ? status.Message
            : "你仍可浏览和制作主题；点击应用时，软件会尝试建立连接。";
        HomeRuntimeInfoBar.Severity = connected
            ? InfoBarSeverity.Success
            : InfoBarSeverity.Informational;
        HomeThemeCountText.Text = themeCount == 0
            ? "还没有可用主题，可以从“用图片制作主题”开始。"
            : $"已找到 {themeCount} 个主题，可直接进入主题库预览。";
    }
}
