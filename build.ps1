$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $ProjectRoot "src"
$AssetsDir = Join-Path $ProjectRoot "assets"
$ScenesDir = Join-Path $AssetsDir "scenes"
$OutDir = Join-Path $ProjectRoot "dist"
$LogoPath = Join-Path $AssetsDir "logo.png"
$ManifestPath = Join-Path $AssetsDir "app.manifest"
$IcoPath = Join-Path $AssetsDir "Parla.ico"
$ExePath = Join-Path $OutDir "Parla.exe"

if (-not (Test-Path $AssetsDir)) { New-Item -ItemType Directory -Path $AssetsDir | Out-Null }
if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$FwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$WpfDir = Join-Path $FwDir "WPF"

if (-not (Test-Path $Csc)) {
    throw "csc.exe not found at $Csc"
}

$Sources = @(
    (Join-Path $SrcDir "AssemblyInfo.cs"),
    (Join-Path $SrcDir "NativeMethods.cs"),
    (Join-Path $SrcDir "IconFactory.cs"),
    (Join-Path $SrcDir "Localization.cs"),
    (Join-Path $SrcDir "SettingsManager.cs"),
    (Join-Path $SrcDir "StartupTask.cs"),
    (Join-Path $SrcDir "GammaOverlayManager.cs"),
    (Join-Path $SrcDir "DisplayController.cs"),
    (Join-Path $SrcDir "AutomationEngine.cs"),
    (Join-Path $SrcDir "GlobalMouseHook.cs"),
    (Join-Path $SrcDir "TarusPalette.cs"),
    (Join-Path $SrcDir "TarusTrayMenuRenderer.cs"),
    (Join-Path $SrcDir "ThemeResources.cs"),
    (Join-Path $SrcDir "OsdPopupWindow.cs"),
    (Join-Path $SrcDir "TestScreenWindow.cs"),
    (Join-Path $SrcDir "SettingsWindow.cs"),
    (Join-Path $SrcDir "MainWindow.cs"),
    (Join-Path $SrcDir "LocalCommands.cs"),
    (Join-Path $SrcDir "LocalPipe.cs"),
    (Join-Path $SrcDir "Program.cs")
)

$Refs = @(
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:$FwDir\System.Xaml.dll",
    "/r:$FwDir\System.Drawing.dll",
    "/r:$FwDir\System.Windows.Forms.dll",
    "/r:$FwDir\System.Management.dll",
    "/r:$FwDir\System.Web.Extensions.dll"
)

$CommonArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/win32manifest:$ManifestPath",
    "/resource:$LogoPath,Parla.logo.png",
    "/out:$ExePath"
) + $Refs

foreach ($sceneName in @("night.jpg", "daylight.jpg", "desert.jpg", "forest.jpg", "cinema.jpg", "gaming.jpg")) {
    $sp = Join-Path $ScenesDir $sceneName
    if (Test-Path $sp) {
        $CommonArgs += "/resource:$sp,Parla.scenes.$sceneName"
    }
}

Write-Host "[1/3] Compiling initial binary..."
& $Csc @CommonArgs @Sources
if ($LASTEXITCODE -ne 0) { throw "Initial compilation failed with exit code $LASTEXITCODE" }

Write-Host "[2/3] Generating multi-size application icon..."
& $ExePath --generate-icon $IcoPath
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed with exit code $LASTEXITCODE" }

Write-Host "[3/3] Embedding icon into final Parla.exe..."
$FinalArgs = $CommonArgs + @("/win32icon:$IcoPath")
for ($attempt = 1; $attempt -le 5; $attempt++) {
    Start-Sleep -Milliseconds 1000
    & $Csc @FinalArgs @Sources
    if ($LASTEXITCODE -eq 0) { break }
    if ($attempt -eq 5) { throw "Final compilation failed with exit code $LASTEXITCODE" }
}

Write-Host "Build succeeded: $ExePath"
