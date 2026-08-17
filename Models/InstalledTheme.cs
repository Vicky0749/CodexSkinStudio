namespace CodexSkinStudio.Models;

public sealed record InstalledTheme(
    string Name,
    string DisplayName,
    string SourceLabel,
    string DirectoryPath,
    string HomeImagePath,
    string SidebarImagePath,
    string ChatImagePath,
    IReadOnlyDictionary<string, string> Tokens);
