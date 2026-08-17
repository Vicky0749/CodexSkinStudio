using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace CodexSkinStudio;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1280, 840));
        RootFrame.Content = new MainPage();
    }
}
