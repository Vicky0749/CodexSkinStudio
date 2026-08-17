# Codex Skin Studio Novice UX Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将 Codex Skin Studio 改造成普通用户首次打开即可理解、可快速选择主题或上传图片制作主题的双入口 WinUI 应用。

**Architecture:** 保留现有单窗口 WinUI 3、ThemeService 和发布模型；在 MainPage 中增加首页并重排现有页面，不改 AutoSkin 运行机制。使用标准 NavigationView、Button、CommandBar、InfoBar、Expander 和 ContentDialog，新增 UI Automation 烟雾测试验证真实运行界面。

**Tech Stack:** C#、WinUI 3、Windows App SDK 1.8、PowerShell UI Automation、.NET 8 Windows、自包含 .NET + 系统 Windows App Runtime。

**Repository constraint:** `D:\codex皮肤切换器\CodexSkinStudio` 不是 Git 仓库。每个阶段使用时间戳备份和独立发布目录作为恢复点，不执行提交。

---

### Task 1: 建立恢复点和失败的 UIA 验收测试

**Files:**
- Create: `D:\codex皮肤切换器\CodexSkinStudio\backups\ux-redesign-20260723\`
- Create: `D:\codex皮肤切换器\CodexSkinStudio\Tests\ux-smoke.ps1`

- [ ] **Step 1: 备份当前源码和正式版清单**

运行：

```powershell
rtk powershell -NoProfile -Command "Copy-Item MainPage.cs,MainWindow.xaml,MainWindow.xaml.cs,App.xaml,App.xaml.cs,CodexSkinStudio.csproj backups\ux-redesign-20260723\"
```

预期：备份目录包含 6 个源码文件，不修改正式版。

- [ ] **Step 2: 编写 UIA 测试**

测试启动指定 EXE，断言首页含“开始使用”“选择现有主题”“用图片制作主题”，然后通过 SelectionItemPattern 进入“制作主题”“效果调整”“设置”，断言分步标题、主按钮和两个高级 Expander 存在。

- [ ] **Step 3: 运行测试确认 RED**

运行：

```powershell
rtk powershell -NoProfile -ExecutionPolicy Bypass -File Tests\ux-smoke.ps1 -ExePath 正式版\CodexSkinStudio.exe
```

预期：FAIL，缺少“首页”或“开始使用”，证明测试能捕获尚未实现的体验。

### Task 2: 实现双入口首页和清晰导航

**Files:**
- Create: `D:\codex皮肤切换器\CodexSkinStudio\MainPage.Home.cs`
- Modify: `D:\codex皮肤切换器\CodexSkinStudio\MainPage.cs`

- [ ] **Step 1: 将 MainPage 改为 partial 并增加 HomePage**

新增字段：

```csharp
private readonly NavigationViewItem HomeNavItem = NavItem("首页", "home", "\uE80F");
private readonly Grid HomePage = new();
private readonly InfoBar HomeRuntimeInfoBar = new() { IsOpen = true, IsClosable = false };
private readonly TextBlock HomeThemeCountText = SecondaryText();
```

- [ ] **Step 2: 使用 NavigationView 自动模式**

```csharp
private readonly NavigationView ShellNavigation = new()
{
    IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
    IsSettingsVisible = false,
    PaneDisplayMode = NavigationViewPaneDisplayMode.Auto,
    OpenPaneLength = 200,
    CompactModeThresholdWidth = 900,
    ExpandedModeThresholdWidth = 1180
};
```

- [ ] **Step 3: 构建首页**

首页必须使用两个标准 Button 作为入口，分别将 `ShellNavigation.SelectedItem` 切换到 `ThemesNavItem` 和 `StudioNavItem`。首页状态通过 `RefreshThemesAndStatusAsync` 更新。

- [ ] **Step 4: 构建并运行 UIA 测试**

运行测试版发布，预期首页断言通过，后续分步断言仍失败。

### Task 3: 实现两步制作流程

**Files:**
- Modify: `D:\codex皮肤切换器\CodexSkinStudio\MainPage.cs`

- [ ] **Step 1: 重命名页面和目标标签**

```csharp
private readonly NavigationViewItem StudioNavItem = NavItem("制作主题", "studio", "\uE7C3");
private readonly NavigationViewItem LayoutNavItem = NavItem("效果调整", "layout", "\uE8A4");
private readonly SelectorBarItem HomeTargetItem = SelectorItem("主页（必选）", "Home", "\uE80F");
private readonly SelectorBarItem SidebarTargetItem = SelectorItem("侧边栏（可选）", "Sidebar", "\uE700");
private readonly SelectorBarItem ChatTargetItem = SelectorItem("聊天页（可选）", "Chat", "\uE8BD");
```

- [ ] **Step 2: 改造第 1 步**

标题改为“第 1 步：选择图片”。空预览增加“选择图片”按钮。Prompt、参考图选项和生图说明进入默认收起的 `Expander Header="AI 生图（可选）"`。

- [ ] **Step 3: 增加下一步验证**

```csharp
private void ContinueToLayout_Click(object sender, RoutedEventArgs e)
{
    if (string.IsNullOrWhiteSpace(_draft.HomeImagePath))
    {
        ShowInfo("还差一步", "请先为主页选择一张图片。", InfoBarSeverity.Warning);
        return;
    }
    ShellNavigation.SelectedItem = LayoutNavItem;
}
```

- [ ] **Step 4: 改造第 2 步**

将主题名称和保存按钮从第 1 步移动到布局页。主题标识和 ColorPicker 放入“高级设置”Expander。增加“恢复推荐值”和“返回选择图片”。

- [ ] **Step 5: 显示滑块实时数值**

新增 `AddSliderField`，表头右侧显示整数百分比；ValueChanged 同时更新数值、预览和草稿。

- [ ] **Step 6: 运行 UIA 测试**

预期首页和两步制作流程断言通过，设置页断言仍失败。

### Task 4: 简化主题库和设置

**Files:**
- Modify: `D:\codex皮肤切换器\CodexSkinStudio\MainPage.cs`

- [ ] **Step 1: 主题库增加制作入口和辅助名称**

在操作区加入“制作新主题”，为刷新、打开目录等图标按钮设置 Tooltip 和 AutomationProperties.Name。

- [ ] **Step 2: 为恢复官方外观增加确认**

在调用 `RestoreAsync` 前显示 `ContentDialog`，默认按钮为关闭/取消；用户明确确认后才执行。

- [ ] **Step 3: 设置页分组**

将生图字段放入 `Expander Header="AI 生图（可选）"`，将目录和端口放入 `Expander Header="高级运行设置"`，两者默认收起。页面顶部显示“普通换肤无需修改这里”。

- [ ] **Step 4: 运行 UIA 测试确认 GREEN**

运行：

```powershell
rtk powershell -NoProfile -ExecutionPolicy Bypass -File Tests\ux-smoke.ps1 -ExePath 测试发布版\CodexSkinStudio.exe
```

预期：所有断言通过，退出码 0。

### Task 5: 构建、视觉检查和正式发布

**Files:**
- Modify generated output only: `D:\codex皮肤切换器\CodexSkinStudio\正式版候选\`
- Replace after verification: `D:\codex皮肤切换器\CodexSkinStudio\正式版\`
- Verify: `D:\OneDrive\Desktop\Codex Skin Studio.lnk`

- [ ] **Step 1: 编译候选版**

```powershell
rtk D:\codex皮肤切换器\.dotnet-sdk\dotnet.exe publish CodexSkinStudio.csproj -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=false -p:SelfContained=true -p:PublishTrimmed=false -p:PublishReadyToRun=false -o 正式版候选
```

预期：退出码 0，候选目录包含 `CodexSkinStudio.exe`、`App.xbf`、`MainWindow.xbf`、`CodexSkinStudio.pri`。

- [ ] **Step 2: 运行真实 UIA 测试**

候选版全部断言通过。

- [ ] **Step 3: 截图检查**

在 1280×840 和 1024×720 检查首页、制作主题、效果调整、主题库、设置。不得有文字重叠、主按钮不可达、标签裁切或空白层级异常。

- [ ] **Step 4: 运行稳定性检查**

候选 EXE 保持运行至少 15 秒，`Responding=True`、主窗口句柄非零、标题为“Codex Skin Studio”，应用日志没有新崩溃记录。

- [ ] **Step 5: 更新正式版和快捷方式**

在确认无运行进程后，用候选文件替换正式版，快捷方式继续指向：

```text
D:\codex皮肤切换器\CodexSkinStudio\正式版\CodexSkinStudio.exe
```

- [ ] **Step 6: 最终验证**

分别从正式 EXE 和桌面快捷方式启动，确认窗口、UIA 断言和文件目标均正确。

