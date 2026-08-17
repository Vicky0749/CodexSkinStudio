using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using System.Text.Json;
using CodexSkinStudio.Models;

namespace CodexSkinStudio.Services;

public sealed record SkinRuntimeStatus(bool IsListening, int? InjectorPid, bool InjectorAlive, string Message);
public sealed record ThemeSaveResult(string DirectoryPath, string Slug, string DisplayName);
public sealed record ThemeRuntimeState(bool CdpAvailable, bool IsActive, string? Theme, string? Layout, IReadOnlyList<string> Themes, string Message);
public sealed record ThemeApplyResult(bool IsApplied, bool RestartedChatGpt, ThemeRuntimeState Runtime, string Message);

public sealed class ThemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<string> CreateOrUpdateThemeAsync(ThemeDraft draft, AppSettings settings)
    {
        // The Studio's normal save action is intentionally non-destructive. A
        // separately named theme is safer than silently replacing an earlier one.
        var saved = await CreateNewThemeAsync(draft, settings);
        return saved.DirectoryPath;
    }

    public async Task<ThemeSaveResult> CreateNewThemeAsync(ThemeDraft draft, AppSettings settings)
    {
        var privateRoot = Path.Combine(settings.AutoSkinRoot, "themes-private");
        Directory.CreateDirectory(privateRoot);
        var requestedSlug = NormalizeSlug(draft.Slug);
        var baseSlug = GetThemeFamilyBaseSlug(privateRoot, requestedSlug);
        var suffix = 1;
        var slug = baseSlug;
        while (Directory.Exists(Path.Combine(privateRoot, slug)))
        {
            suffix++;
            slug = $"{baseSlug}-{suffix}";
        }

        var displayName = GetThemeFamilyBaseDisplayName(NormalizeDisplayName(draft.Name), requestedSlug, baseSlug);
        if (suffix > 1) displayName = $"{displayName} {suffix}";
        return await SaveThemeAsync(draft, settings, slug, displayName);
    }

    private static async Task<ThemeSaveResult> SaveThemeAsync(ThemeDraft draft, AppSettings settings, string slug, string displayName)
    {
        ValidateDraft(draft, settings, slug);
        var themeDirectory = Path.Combine(settings.AutoSkinRoot, "themes-private", slug);
        Directory.CreateDirectory(themeDirectory);

        var homeFile = await CopyImageAsync(draft.HomeImagePath!, themeDirectory, "home");
        var chatSource = string.IsNullOrWhiteSpace(draft.ChatImagePath) ? draft.HomeImagePath! : draft.ChatImagePath!;
        var chatFile = await CopyImageAsync(chatSource, themeDirectory, "chat");
        string? sidebarFile = null;
        if (!string.IsNullOrWhiteSpace(draft.SidebarImagePath))
        {
            sidebarFile = await CopyImageAsync(draft.SidebarImagePath!, themeDirectory, "sidebar");
        }

        var art = new Dictionary<string, string>
        {
            ["home"] = homeFile,
            ["chat"] = chatFile
        };
        if (sidebarFile is not null)
        {
            art["sidebar"] = sidebarFile;
        }

        var manifest = new Dictionary<string, object?>
        {
            ["name"] = slug,
            ["order"] = 10,
            ["default"] = false,
            ["notes"] = new Dictionary<string, string> { ["zh"] = "由 Codex Skin Studio 生成的本地私有主题。" },
            ["meta"] = new Dictionary<string, string>
            {
                ["button"] = displayName,
                ["brand"] = displayName,
                ["edition"] = draft.Edition,
                ["signature"] = draft.Signature
            },
            ["art"] = art,
            ["cards"] = new Dictionary<string, object?>
            {
                ["subtitles"] = new[] { "理解与探索", "创作与实现", "审查与完善", "定位与修复" },
                ["icons"] = new[] { "wand", "code", "scales", "wrench" },
                ["opacity"] = 0.91
            },
            ["composer"] = new Dictionary<string, string> { ["placeholder"] = "写下你的想法..." },
            ["tokens"] = BuildTokens(draft)
        };

        var manifestPath = Path.Combine(themeDirectory, "theme.json");
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
        return new ThemeSaveResult(themeDirectory, slug, displayName);
    }

    public async Task<ProcessResult> ValidateThemesAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var injector = Path.Combine(settings.AutoSkinRoot, "scripts", "injector.mjs");
        return await ProcessRunner.RunAsync("node.exe", new[] { injector, "--themes" }, settings.AutoSkinRoot, cancellationToken);
    }

    public async Task<ProcessResult> ApplyAsync(ThemeDraft draft, AppSettings settings, CancellationToken cancellationToken = default)
    {
        return await ApplyExistingAsync(draft.Slug, draft.LayoutMode, settings, cancellationToken);
    }

    public async Task<ProcessResult> ApplyExistingAsync(string themeName, string layoutMode, AppSettings settings, CancellationToken cancellationToken = default)
    {
        var startScript = Path.Combine(settings.AutoSkinRoot, "scripts", "start-dream-skin.ps1");
        var start = await ProcessRunner.RunAsync(
            "powershell.exe",
            new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", startScript, "-Port", settings.Port.ToString(), "-RestartExisting" },
            settings.AutoSkinRoot,
            cancellationToken);
        if (start.ExitCode != 0)
        {
            return start;
        }

        var switchScript = Path.Combine(settings.AutoSkinRoot, "scripts", "set-theme.mjs");
        return await ProcessRunner.RunAsync(
            "node.exe",
            new[] { switchScript, themeName, layoutMode, "--port", settings.Port.ToString() },
            settings.AutoSkinRoot,
            cancellationToken);
    }

    public async Task<ThemeApplyResult> ApplyAndVerifyAsync(string themeName, string layoutMode, AppSettings settings, CancellationToken cancellationToken = default)
    {
        var before = await GetActiveThemeAsync(settings, cancellationToken);
        var restartedChatGpt = false;

        // Existing injected themes switch instantly. Reload the injector only when a
        // newly saved theme is not yet in its manifest, or no skin is active.
        if (!before.IsActive || !before.Themes.Contains(themeName, StringComparer.OrdinalIgnoreCase))
        {
            var startScript = Path.Combine(settings.AutoSkinRoot, "scripts", "start-dream-skin.ps1");
            var arguments = new List<string> { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", startScript, "-Port", settings.Port.ToString() };
            if (!before.CdpAvailable)
            {
                arguments.Add("-RestartExisting");
                restartedChatGpt = true;
            }

            var start = await ProcessRunner.RunAsync("powershell.exe", arguments, settings.AutoSkinRoot, cancellationToken);
            if (start.ExitCode != 0)
            {
                return new ThemeApplyResult(false, restartedChatGpt, before, start.Combined);
            }
        }

        var switchScript = Path.Combine(settings.AutoSkinRoot, "scripts", "set-theme.mjs");
        var switched = await ProcessRunner.RunAsync(
            "node.exe",
            new[] { switchScript, themeName, layoutMode, "--port", settings.Port.ToString() },
            settings.AutoSkinRoot,
            cancellationToken);
        if (switched.ExitCode != 0)
        {
            return new ThemeApplyResult(false, restartedChatGpt, before, switched.Combined);
        }

        var after = await GetActiveThemeAsync(settings, cancellationToken);
        var applied = after.IsActive && string.Equals(after.Theme, themeName, StringComparison.OrdinalIgnoreCase) && string.Equals(after.Layout, layoutMode, StringComparison.OrdinalIgnoreCase);
        var message = applied
            ? $"Codex 桌面端已应用主题“{themeName}”"
            : $"主题切换没有生效：{after.Message}";
        return new ThemeApplyResult(applied, restartedChatGpt, after, message);
    }

    public async Task<ThemeRuntimeState> GetActiveThemeAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var cdpAvailable = await IsDebugPortReadyAsync(settings.Port);
        if (!cdpAvailable)
        {
            return new ThemeRuntimeState(false, false, null, null, Array.Empty<string>(), "未检测到 Codex 桌面端的皮肤连接");
        }

        var switchScript = Path.Combine(settings.AutoSkinRoot, "scripts", "set-theme.mjs");
        var result = await ProcessRunner.RunAsync("node.exe", new[] { switchScript, "--list", "--port", settings.Port.ToString() }, settings.AutoSkinRoot, cancellationToken);
        if (result.ExitCode != 0)
        {
            return new ThemeRuntimeState(true, false, null, null, Array.Empty<string>(), string.IsNullOrWhiteSpace(result.Combined) ? "皮肤尚未注入 Codex 桌面端" : result.Combined);
        }

        try
        {
            using var document = JsonDocument.Parse(result.StandardOutput);
            var root = document.RootElement;
            var ok = root.TryGetProperty("ok", out var okNode) && okNode.GetBoolean();
            var theme = root.TryGetProperty("theme", out var themeNode) ? themeNode.GetString() : null;
            var layout = root.TryGetProperty("layout", out var layoutNode) ? layoutNode.GetString() : null;
            var themes = root.TryGetProperty("themes", out var themesNode) && themesNode.ValueKind == JsonValueKind.Array
                ? themesNode.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).ToArray()
                : Array.Empty<string>();
            return new ThemeRuntimeState(true, ok, theme, layout, themes, ok ? $"已应用：{theme}" : "皮肤尚未注入 Codex 桌面端");
        }
        catch
        {
            return new ThemeRuntimeState(true, false, null, null, Array.Empty<string>(), "无法读取 Codex 桌面端的当前皮肤状态");
        }
    }

    public Task<ProcessResult> RestoreAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var restoreScript = Path.Combine(settings.AutoSkinRoot, "scripts", "restore-dream-skin.ps1");
        return ProcessRunner.RunAsync(
            "powershell.exe",
            new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", restoreScript, "-Port", settings.Port.ToString() },
            settings.AutoSkinRoot,
            cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListThemesAsync(AppSettings settings)
    {
        var names = new List<string>();
        foreach (var rootName in new[] { "themes", "themes-private" })
        {
            var root = Path.Combine(settings.AutoSkinRoot, rootName);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                if (File.Exists(Path.Combine(directory, "theme.json")))
                {
                    names.Add(Path.GetFileName(directory));
                }
            }
        }

        await Task.CompletedTask;
        return names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<IReadOnlyList<InstalledTheme>> LoadThemesAsync(AppSettings settings)
    {
        var themes = new List<InstalledTheme>();
        foreach (var rootName in new[] { "themes", "themes-private" })
        {
            var root = Path.Combine(settings.AutoSkinRoot, rootName);
            if (!Directory.Exists(root)) continue;
            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                var manifestPath = Path.Combine(directory, "theme.json");
                if (!File.Exists(manifestPath)) continue;
                try
                {
                    using var document = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));
                    var manifest = document.RootElement;
                    var name = manifest.TryGetProperty("name", out var nameNode) && !string.IsNullOrWhiteSpace(nameNode.GetString())
                        ? nameNode.GetString()!
                        : Path.GetFileName(directory);
                    var displayName = name;
                    if (manifest.TryGetProperty("meta", out var meta) && meta.TryGetProperty("button", out var button) && !string.IsNullOrWhiteSpace(button.GetString()))
                    {
                        displayName = button.GetString()!;
                    }

                    var art = manifest.TryGetProperty("art", out var artNode) ? artNode : default;
                    var homeName = GetString(art, "home") ?? "art.png";
                    var chatName = GetString(art, "chat") ?? homeName;
                    var sidebarName = GetString(art, "sidebar") ?? chatName;
                    var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
                    if (manifest.TryGetProperty("tokens", out var tokenNode) && tokenNode.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var property in tokenNode.EnumerateObject())
                        {
                            if (property.Value.ValueKind == JsonValueKind.String) tokens[property.Name] = property.Value.GetString()!;
                        }
                    }
                    themes.Add(new InstalledTheme(
                        name,
                        displayName,
                        rootName == "themes-private" ? "本地私有主题" : "内置主题",
                        directory,
                        Path.Combine(directory, homeName),
                        Path.Combine(directory, sidebarName),
                        Path.Combine(directory, chatName),
                        tokens));
                }
                catch
                {
                }
            }
        }

        return themes.OrderBy(theme => theme.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public async Task<SkinRuntimeStatus> GetStatusAsync(AppSettings settings)
    {
        var listening = await IsDebugPortReadyAsync(settings.Port);

        int? injectorPid = null;
        var statePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexDreamSkin",
            "state.json");
        try
        {
            using var state = JsonDocument.Parse(await File.ReadAllTextAsync(statePath));
            injectorPid = state.RootElement.GetProperty("injectorPid").GetInt32();
        }
        catch
        {
        }

        var injectorAlive = injectorPid is not null && IsProcessAlive(injectorPid.Value);
        var runtime = await GetActiveThemeAsync(settings);
        var message = listening && injectorAlive && runtime.IsActive
            ? $"Codex 桌面端已应用“{runtime.Theme}” · {(runtime.Layout == "banner" ? "横幅" : "全屏")}" 
            : runtime.Message;
        return new SkinRuntimeStatus(listening, injectorPid, injectorAlive, message);
    }

    private static Dictionary<string, string> BuildTokens(ThemeDraft draft)
    {
        var homePosition = $"{draft.HomeX:0}% {draft.HomeY:0}%";
        var chatPosition = $"{draft.ChatX:0}% {draft.ChatY:0}%";
        var sidebarPosition = $"{draft.SidebarX:0}% {draft.SidebarY:0}%";
        var overlay = Math.Clamp(draft.OverlayStrength / 100d, 0.2, 0.95);
        return new Dictionary<string, string>
        {
            ["--dream-ink"] = draft.Ink,
            ["--dream-purple"] = draft.AccentDark,
            ["--dream-violet"] = draft.AccentMid,
            ["--dream-pink"] = draft.AccentLight,
            ["--dream-page-bg-0"] = draft.CanvasLight,
            ["--dream-page-bg-1"] = draft.CanvasTint,
            ["--dream-page-glow-a"] = "rgba(58, 141, 145, .22)",
            ["--dream-page-glow-b"] = "rgba(224, 122, 95, .16)",
            ["--dream-hero-art-size"] = $"auto {draft.HomeZoom:0}%",
            ["--dream-hero-art-position"] = homePosition,
            ["--dream-fullscreen-art-size"] = $"auto {draft.HomeZoom:0}%",
            ["--dream-fullscreen-art-position"] = homePosition,
            ["--dream-polaroid-art-size"] = "cover",
            ["--dream-polaroid-art-position"] = homePosition,
            ["--dream-hero-overlay"] = $"linear-gradient(90deg, rgba(252,253,251,{overlay:0.00}) 0%, rgba(252,253,251,.58) 50%, rgba(252,253,251,.10) 78%, transparent 100%)",
            ["--dream-fullscreen-overlay-width"] = "100%",
            ["--dream-fullscreen-overlay"] = $"linear-gradient(90deg, rgba(252,253,251,{overlay:0.00}) 0%, rgba(252,253,251,.48) 48%, rgba(252,253,251,.08) 76%, transparent 100%)",
            ["--dream-fullscreen-wash"] = "linear-gradient(180deg, rgba(252,253,251,.06), rgba(252,253,251,.14))",
            ["--dream-hero-title-color"] = draft.Ink,
            ["--dream-hero-subtitle-color"] = "rgba(38, 50, 56, .82)",
            ["--dream-hero-title-shadow"] = "0 1px 0 rgba(255,255,255,.96)",
            ["--dream-hero-chip-color"] = draft.AccentDark,
            ["--dream-hero-chip-bg"] = "rgba(255,255,255,.76)",
            ["--dream-hero-chip-line"] = "rgba(23,107,112,.24)",
            ["--dream-hero-subtitle"] = "\"让灵感自然进入每一次对话。\"",
            ["--dream-chat-art-size"] = $"auto {draft.ChatZoom:0}%",
            ["--dream-chat-art-position"] = chatPosition,
            ["--dream-chat-art-opacity"] = (draft.ChatOpacity / 100d).ToString("0.000", CultureInfo.InvariantCulture),
            ["--dream-chat-wash"] = "rgba(252,253,251,.84)",
            ["--dream-sidebar-art-size"] = $"auto {draft.SidebarZoom:0}%",
            ["--dream-sidebar-art-position"] = sidebarPosition,
            ["--dream-sidebar-art-opacity"] = (draft.SidebarOpacity / 100d).ToString("0.000", CultureInfo.InvariantCulture),
            ["--dream-sidebar-wash"] = "linear-gradient(180deg, rgba(252,253,251,.72), rgba(238,243,241,.58))"
        };
    }

    private static async Task<string> CopyImageAsync(string sourcePath, string directory, string baseName)
    {
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp"))
        {
            extension = ".png";
        }
        var fileName = baseName + extension;
        var destination = Path.Combine(directory, fileName);
        await using var source = File.OpenRead(sourcePath);
        await using var target = File.Create(destination);
        await source.CopyToAsync(target);
        return fileName;
    }

    private static void ValidateDraft(ThemeDraft draft, AppSettings settings, string slug)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z][a-z0-9]*(-[a-z0-9]+)*$"))
        {
            throw new InvalidOperationException("主题标识只能使用小写字母、数字和短横线。");
        }
        if (string.IsNullOrWhiteSpace(draft.HomeImagePath) || !File.Exists(draft.HomeImagePath))
        {
            throw new InvalidOperationException("请先为主页选择或生成图片。");
        }
        if (!Directory.Exists(settings.AutoSkinRoot))
        {
            throw new DirectoryNotFoundException("找不到 Codex AutoSkin 目录，请在设置中检查路径。");
        }
    }

    private static bool IsProcessAlive(int pid)
    {
        try
        {
            return !Process.GetProcessById(pid).HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static string? GetString(JsonElement parent, string propertyName)
    {
        return parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static async Task<bool> IsDebugPortReadyAsync(int port)
    {
        foreach (var host in new[] { "127.0.0.1", "::1" })
        {
            try
            {
                using var client = new TcpClient();
                using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(700));
                await client.ConnectAsync(host, port, timeout.Token);
                return true;
            }
            catch
            {
            }
        }
        return false;
    }

    private static string NormalizeSlug(string? value)
    {
        var normalized = System.Text.RegularExpressions.Regex.Replace((value ?? string.Empty).ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(normalized)) normalized = "skin";
        if (!char.IsLetter(normalized[0])) normalized = "skin-" + normalized;
        return normalized;
    }

    private static string GetThemeFamilyBaseSlug(string privateRoot, string requestedSlug)
    {
        // When the previous save returned "my-skin-2026-2", retain the original
        // family on the next save so it becomes "my-skin-2026-3", not "...-2-2".
        var match = System.Text.RegularExpressions.Regex.Match(requestedSlug, "^(?<base>[a-z][a-z0-9]*(?:-[a-z0-9]+)*)-(?<sequence>[2-9][0-9]*)$");
        if (match.Success)
        {
            var candidate = match.Groups["base"].Value;
            if (Directory.Exists(Path.Combine(privateRoot, candidate))) return candidate;
        }
        return requestedSlug;
    }

    private static string GetThemeFamilyBaseDisplayName(string requestedName, string requestedSlug, string baseSlug)
    {
        if (string.Equals(requestedSlug, baseSlug, StringComparison.OrdinalIgnoreCase)) return requestedName;

        var match = System.Text.RegularExpressions.Regex.Match(requestedSlug, "-(?<sequence>[2-9][0-9]*)$");
        if (!match.Success) return requestedName;

        var generatedSuffix = " " + match.Groups["sequence"].Value;
        return requestedName.EndsWith(generatedSuffix, StringComparison.Ordinal)
            ? requestedName[..^generatedSuffix.Length].TrimEnd()
            : requestedName;
    }

    private static string NormalizeDisplayName(string? value) => string.IsNullOrWhiteSpace(value) ? "我的新皮肤" : value.Trim();
}
