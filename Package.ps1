[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Push-Location -LiteralPath $PSScriptRoot
try {
    & .\Build.ps1 -Test
    $id = [Guid]::NewGuid().ToString('N')
    $stage = New-Item -ItemType Directory -Path "out\package-$id"
    $name = 'StarryDesktop-v7.0.0-win-x64.zip'
    $zip = Join-Path $stage.FullName $name
    $helpName = (-join ([char[]](0x4F7F,0x7528,0x8BF4,0x660E))) + '.txt'
    $dir = New-Item -ItemType Directory -Path (Join-Path $stage.FullName 'StarryDesktop')
    # Only include fresh build outputs and tracked documentation.
    Copy-Item -LiteralPath out\Summit.exe,assets\Alpine.png,assets\Summit.png,LICENSE -Destination $dir.FullName
    Copy-Item -LiteralPath Portable.md -Destination (Join-Path $dir.FullName $helpName)
    Copy-Item -LiteralPath README.en.md -Destination (Join-Path $dir.FullName 'Readme-English.txt')
    [IO.Compression.ZipFile]::CreateFromDirectory($dir.FullName, $zip, [IO.Compression.CompressionLevel]::Optimal, $true, [Text.Encoding]::UTF8)
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$zip.sha256", "$hash  $name" + [char]10, [Text.Encoding]::ASCII)
    Write-Output "Portable ZIP: $zip"
    Write-Output "SHA-256: $hash"
} finally {
    Pop-Location
}
