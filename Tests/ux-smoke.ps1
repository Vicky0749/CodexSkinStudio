param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Find-ElementByName {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [string]$Name
    )

    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty,
        $Name)
    return $Root.FindFirst(
        [System.Windows.Automation.TreeScope]::Descendants,
        $condition)
}

function Assert-Element {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [string]$Name
    )

    $element = Find-ElementByName -Root $Root -Name $Name
    if ($null -eq $element) {
        throw "Expected UI element was not found: $Name"
    }
}

function Select-NavigationItem {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [string]$Name
    )

    $element = Find-ElementByName -Root $Root -Name $Name
    if ($null -eq $element) {
        throw "Navigation item was not found: $Name"
    }

    $pattern = $element.GetCurrentPattern(
        [System.Windows.Automation.SelectionItemPattern]::Pattern)
    $pattern.Select()
    Start-Sleep -Milliseconds 900
}

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "Executable does not exist: $ExePath"
}

$process = Start-Process -FilePath $ExePath -WorkingDirectory (Split-Path $ExePath) -WindowStyle Minimized -PassThru

try {
    $deadline = (Get-Date).AddSeconds(20)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
    } while (
        $process.MainWindowHandle -eq [IntPtr]::Zero -and
        -not $process.HasExited -and
        (Get-Date) -lt $deadline)

    if ($process.HasExited) {
        throw "Application exited with code $($process.ExitCode)."
    }
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) {
        throw "Application did not create a main window."
    }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle(
        $process.MainWindowHandle)

    foreach ($name in @(
        "首页",
        "制作主题",
        "效果调整",
        "主题库",
        "设置",
        "开始使用",
        "选择现有主题",
        "用图片制作主题"
    )) {
        Assert-Element -Root $root -Name $name
    }

    Select-NavigationItem -Root $root -Name "制作主题"
    foreach ($name in @(
        "第 1 步：选择图片",
        "下一步：调整效果",
        "AI 生图（可选）"
    )) {
        Assert-Element -Root $root -Name $name
    }

    Select-NavigationItem -Root $root -Name "效果调整"
    foreach ($name in @(
        "第 2 步：调整并保存",
        "恢复推荐值",
        "保存主题"
    )) {
        Assert-Element -Root $root -Name $name
    }

    Select-NavigationItem -Root $root -Name "设置"
    foreach ($name in @(
        "普通换肤无需修改这里",
        "AI 生图（可选）",
        "高级运行设置"
    )) {
        Assert-Element -Root $root -Name $name
    }

    Write-Host "PASS: novice UX smoke test"
}
catch {
    Write-Error "FAIL: $($_.Exception.Message)"
    exit 1
}
finally {
    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
    }
}

