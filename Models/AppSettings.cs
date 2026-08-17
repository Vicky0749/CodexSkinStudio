namespace CodexSkinStudio.Models;

public sealed class AppSettings
{
    public string BaseUrl { get; set; } = "https://api.kkrich.ltd/v1";
    public string Model { get; set; } = "gpt-image-1";
    public string Quality { get; set; } = "auto";
    public bool RememberApiKey { get; set; }
    public string AutoSkinRoot { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".codex",
        "skills",
        "codex-autoskin");
    public int Port { get; set; } = 9335;
}
