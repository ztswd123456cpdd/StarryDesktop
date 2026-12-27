[CmdletBinding()]
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$md = Join-Path $env:windir 'System32\WinMetadata'
$csc = Join-Path $fw 'csc.exe'
if (-not [Environment]::Is64BitProcess -or -not (Test-Path -LiteralPath $csc)) {
    throw 'Run in 64-bit Windows PowerShell with .NET Framework 4.8 installed.'
}

# Keep the order of the partial Dock class initializers (Files before Running).
$sources = @(
    'Main','Panel','Desktop','Files','Meters','Cards','Dock','Scene','Levels',
    'Options','Effects','Island','ControlDesk','Running','Switcher','Access',
    'Finder','QuickLook','Shortcuts','Verge','Ribbon','Visibility','QuickSystem',
    'SystemMenus','Bluetooth','Tray','AudioMixer','Next','Stacks','Unified'
) | ForEach-Object { "src\$_.cs" }
$options = @(
    '/nologo','/utf8output','/codepage:65001','/unsafe+','/platform:x64',
    '/win32manifest:src\Summit.manifest','/win32icon:assets\Summit.ico',
    '/r:System.Web.Extensions.dll','/r:System.Management.dll','/r:System.Data.dll',
    '/r:Microsoft.CSharp.dll','/r:System.IO.Compression.FileSystem.dll',
    '/r:System.IO.Compression.dll',"/r:$fw\System.Runtime.dll",
    "/r:$fw\System.Runtime.WindowsRuntime.dll","/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/r:$fw\WPF\UIAutomationClient.dll","/r:$fw\WPF\UIAutomationTypes.dll","/r:$fw\WPF\WindowsBase.dll"
)
foreach ($api in 'Foundation','Media','Storage','Data','Graphics','Devices') {
    $ref = Join-Path $md "Windows.$api.winmd"
    if (-not (Test-Path -LiteralPath $ref)) { throw "Missing Windows metadata: $ref" }
    $options += "/r:$ref"
}

Push-Location -LiteralPath $PSScriptRoot
try {
    $null = New-Item -ItemType Directory -Force -Path out
    & $csc @options /target:winexe /optimize+ /out:out\Summit.exe @sources
    if ($LASTEXITCODE -ne 0) { throw 'StarryDesktop compilation failed.' }
    Copy-Item -LiteralPath assets\Alpine.png,assets\Summit.png,LICENSE -Destination out -Force
    $helpName = -join ([char[]](0x4F7F,0x7528,0x8BF4,0x660E))
    Copy-Item -LiteralPath README.md -Destination "out\$helpName.txt" -Force
    Write-Output 'Built out\Summit.exe'
    if ($Test) {
        $testDir = 'out\check-' + [Guid]::NewGuid().ToString('N')
        $null = New-Item -ItemType Directory -Path $testDir
        Copy-Item -LiteralPath out\Alpine.png,out\Summit.png -Destination $testDir
        & $csc @options /target:exe /main:Dock "/out:$testDir\Checks.exe" @sources tests\Checks.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & ".\$testDir\Checks.exe"
        if ($LASTEXITCODE -ne 0) { throw 'StarryDesktop checks failed.' }
    }
} finally {
    Pop-Location
}
