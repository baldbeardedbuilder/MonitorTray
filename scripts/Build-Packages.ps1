<#
.SYNOPSIS
  Builds unsigned x64 and ARM64 MSIX packages from the current source.
  With -Store, builds a single x64 + ARM64 .msixbundle for Store submission.

.DESCRIPTION
  Temporarily rewrites Package.appxmanifest (version and, with -Store, the
  Microsoft Store identity), packages with the WinApp CLI, then restores the
  manifest. The committed manifest keeps the LLC identity used for signing the
  GitHub release packages.

.EXAMPLE
  .\scripts\Build-Packages.ps1 -Version 0.9.0 -Store -OutputDir $HOME\Desktop
#>
param(
  [Parameter(Mandatory)][string]$Version,
  [Parameter(Mandatory)][string]$OutputDir,
  [switch]$Store
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repoRoot 'MonitorTray\MonitorTray.csproj'
$manifestPath = Join-Path $repoRoot 'MonitorTray\Package.appxmanifest'

# MSIX versions need four parts (X.Y.Z.0)
if (($Version -split '\.').Length -eq 3) { $Version = "$Version.0" }

$StoreName = 'BaldBeardedBuilder.MonitorTray'
$StorePublisher = 'CN=A8D6094E-1226-4E9C-B256-B81D585303AC'

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$OutputDir = (Resolve-Path $OutputDir).Path

$original = [IO.File]::ReadAllBytes($manifestPath)
try {
  [xml]$manifest = Get-Content $manifestPath
  $manifest.Package.Identity.Version = $Version
  if ($Store) {
    $manifest.Package.Identity.Name = $StoreName
    $manifest.Package.Identity.Publisher = $StorePublisher
  }
  $manifest.Save($manifestPath)

  if ($Store) {
    # The Store takes a single upload, so bundle both architectures together.
    $out = Join-Path $OutputDir "MonitorTray_${Version}_x64_arm64.msixbundle"
    winapp package $project -c Release --arch x64 --arch arm64 --no-sign --output $out
    if ($LASTEXITCODE -ne 0) { throw 'winapp package failed for the Store bundle' }
  }
  else {
    foreach ($arch in 'x64', 'arm64') {
      $out = Join-Path $OutputDir "MonitorTray_${Version}_$arch.msix"
      winapp package $project -c Release --arch $arch --no-sign --output $out
      if ($LASTEXITCODE -ne 0) { throw "winapp package failed for $arch" }
    }
  }
}
finally {
  [IO.File]::WriteAllBytes($manifestPath, $original)
}
