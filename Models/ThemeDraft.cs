namespace CodexSkinStudio.Models;

public sealed class ThemeDraft
{
    public string Name { get; set; } = "我的新皮肤";
    public string Slug { get; set; } = "my-skin-2026";
    public string Brand { get; set; } = "My Codex Skin";
    public string Edition { get; set; } = "Private Studio Edition";
    public string Signature { get; set; } = "Created locally";
    public string LayoutMode { get; set; } = "fullscreen";

    public string? HomeImagePath { get; set; }
    public string? SidebarImagePath { get; set; }
    public string? ChatImagePath { get; set; }

    public double HomeZoom { get; set; } = 100;
    public double HomeX { get; set; } = 70;
    public double HomeY { get; set; } = 20;
    public double OverlayStrength { get; set; } = 65;

    public double SidebarZoom { get; set; } = 100;
    public double SidebarX { get; set; } = 50;
    public double SidebarY { get; set; } = 35;
    public double SidebarOpacity { get; set; } = 18;

    public double ChatZoom { get; set; } = 100;
    public double ChatX { get; set; } = 65;
    public double ChatY { get; set; } = 35;
    public double ChatOpacity { get; set; } = 8;

    public string Ink { get; set; } = "#263238";
    public string AccentDark { get; set; } = "#176B70";
    public string AccentMid { get; set; } = "#3A8D91";
    public string AccentLight { get; set; } = "#E07A5F";
    public string CanvasLight { get; set; } = "#FCFDFB";
    public string CanvasTint { get; set; } = "#EEF3F1";

    public string? GetImage(SkinTarget target) => target switch
    {
        SkinTarget.Home => HomeImagePath,
        SkinTarget.Sidebar => SidebarImagePath,
        _ => ChatImagePath
    };

    public void SetImage(SkinTarget target, string path)
    {
        switch (target)
        {
            case SkinTarget.Home:
                HomeImagePath = path;
                break;
            case SkinTarget.Sidebar:
                SidebarImagePath = path;
                break;
            default:
                ChatImagePath = path;
                break;
        }
    }
}
