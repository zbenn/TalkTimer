param([switch]$Test,[switch]$IconOnly,[switch]$OfficeTest)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Push-Location -LiteralPath $PSScriptRoot
try {
    foreach ($out in @('work','dist')) { if (!(Test-Path -LiteralPath $out)) { New-Item -ItemType Directory -Path $out | Out-Null } }
    $fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
    if (!(Test-Path -LiteralPath $fx)) { $fx=Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319" }
    $compiler=Join-Path $fx 'csc.exe'
    $common=@('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:anycpu',"/lib:$fx\WPF",
        '/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xml.dll,System.Core.dll',
        '/win32manifest:src\app.manifest','src\Core.cs','src\UiText.cs','src\Windows.cs','src\RunningShows.cs','src\Wps.cs','src\Badge.cs')
    & $compiler /target:exe /out:work\Icons.exe @common tests\Icons.cs
    if ($LASTEXITCODE) {throw 'Icon tool build failed'}
    & .\work\Icons.exe
    if ($LASTEXITCODE) {throw 'Icon generation failed'}
    if ($IconOnly) {return}
    $desktop=$common+@('/win32icon:work\TalkTimer.ico','/resource:src\Panel.xaml,Panel.xaml','src\Panel.cs','src\App.cs')
    New-Item -ItemType Directory -Force -Path work\wps11 | Out-Null
    # A single application handles both Microsoft PowerPoint and WPS Presentation.
    New-Item -ItemType Directory -Force -Path dist\app | Out-Null
    & $compiler /target:winexe /out:dist\app\TalkTimer.exe /main:TalkTimer.Program @desktop
    if ($LASTEXITCODE) {throw 'Desktop build failed'}
    if ($OfficeTest) {
        & $compiler /target:exe /out:work\OfficeSmoke.exe /main:TalkTimer.OfficeSmoke /r:Microsoft.CSharp.dll @desktop tests\OfficeSmoke.cs
        if ($LASTEXITCODE) {throw 'Live test build failed'}
        & .\work\OfficeSmoke.exe
        if ($LASTEXITCODE) {throw 'Live PowerPoint test did not pass'}
    }
    if ($Test) {
        & $compiler /target:exe /out:work\Tests.exe /main:TalkTimer.Tests @desktop tests\Tests.cs tests\NativeTests.cs tests\WpsTests.cs
        if ($LASTEXITCODE) {throw 'Test build failed'}
        & .\work\Tests.exe
        if ($LASTEXITCODE) {throw 'Tests failed'}
    }
} finally { Pop-Location }
