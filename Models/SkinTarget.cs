namespace CodexSkinStudio.Models;

public enum SkinTarget
{
    Home,
    Sidebar,
    Chat
}

public sealed record SkinTargetDefinition(
    SkinTarget Target,
    string DisplayName,
    string Size,
    string AspectHint,
    string PromptTemplate);

public static class SkinTargetCatalog
{
    public static SkinTargetDefinition Get(SkinTarget target) => target switch
    {
        SkinTarget.Home => new(
            target,
            "主页",
            "1536 x 1024",
            "横向 3:2，主体靠右，左侧保留干净交互区",
            "Create a polished landscape illustration for a desktop AI chat home screen. Keep the main subject in the right 40 percent. Keep the left 50 percent calm, clean, and low-detail for live interface controls. No text, logo, watermark, border, fake buttons, panels, or user interface."),
        SkinTarget.Sidebar => new(
            target,
            "侧边栏",
            "1024 x 1536",
            "纵向 2:3，低对比，上半部留出导航文字区",
            "Create a refined vertical decorative illustration for a narrow desktop navigation sidebar. Use a tall 2:3 composition. Keep the center and upper area low-contrast and uncluttered for navigation labels. Place recognizable character details near the lower third or outer edge. No text, logo, watermark, border, fake controls, or interface."),
        _ => new(
            target,
            "聊天页",
            "1536 x 1024",
            "横向 3:2，主体靠右下，消息区必须低对比",
            "Create a subtle landscape background illustration for a desktop chat conversation. Keep the subject toward the right or lower-right. Keep the center and left side low-detail and low-contrast so live messages remain dominant. No text, logo, watermark, border, fake cards, or interface. Avoid high-contrast detail behind the message area.")
    };
}
