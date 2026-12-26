# SPDX-License-Identifier: AGPL-3.0-only
#
# Both halves of the committed sample C# mod, built the way a modder builds them, so the sample screen can be
# drawn with the screen that mod brings (work/m6-sample-mod/goal.md, *Screen*). The half that draws is the one
# built, because its build builds the other with it and lays out both of the packs a player installs: the
# mod's own, carrying the code the simulation ticks, and the one carrying its screen.
#
#   pwsh -NoProfile -File .github/sample-mod-screen.ps1 -Sources <feed,feed> -Folder <a folder outside the checkout>
#
# What it leaves, which is what a capture of the codemod case names with --mod:
#
#   <folder>/SampleCodeMod/bin/Debug/net10.0/pack           the pack that carries the mod's simulation code
#   <folder>/SampleCodeMod.Screens/bin/Debug/net10.0/pack   the pack that carries its screen
#
# Both paths are printed, so a log says where the capture after this read its packs from.
#
# As with the determinism trail (.github/sample-mod-trail.ps1), the copy is built outside the checkout with
# nothing of this repository above it: a project under this repository would read its build settings, and a
# modder's folder has none of them. The build is therefore part of what is proved, and a system the mod's
# drawing half does not build on fails here.
#
# Exit code 0 = both packs were laid out, 1 = the copy or the build failed.

[CmdletBinding()]
param(
    # The NuGet sources the mod's restore may use, comma separated: folders, URLs, or both. One string and not
    # an array, because pwsh -File hands a script every argument as one string.
    [Parameter(Mandatory)][string]$Sources,

    # Where the sample is copied to and built, outside the checkout.
    [Parameter(Mandatory)][string]$Folder
)

$ErrorActionPreference = 'Stop'

# pwsh 7.4 and later turn a non-zero exit from a native command into a terminating error under that
# preference. This script says which step failed, with its exit code and what the build printed, which is more
# use in a CI log than the runtime's own message.
$PSNativeCommandUseErrorActionPreference = $false

# The repository as found from this script and not from the working directory, so the command is the same
# whatever folder it is run from.
$repository = Split-Path -Parent $PSScriptRoot

# The two folders of the committed mod, and the one whose build lays out a pack of each.
$halves = @('SampleCodeMod', 'SampleCodeMod.Screens')
$built = Join-Path $Folder 'SampleCodeMod.Screens/SampleCodeMod.Screens.csproj'

# The committed files of one folder as a modder would have them: its own files, and none of the output of a
# build that may have been run on it in the checkout.
function Copy-Half {
    param([string]$Half)

    $source = Join-Path $repository "samples/$Half"
    $destination = Join-Path $Folder $Half
    $skipped = [System.IO.Path]::DirectorySeparatorChar
    foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
        $relative = [System.IO.Path]::GetRelativePath($source, $file.FullName)
        if ($relative -like "bin$skipped*" -or $relative -like "obj$skipped*") {
            continue
        }

        $copy = Join-Path $destination $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $copy
    }
}

# The restore settings the copy is given: the sources it was handed and nothing else, its own package folder,
# and no fallback folder - a fallback NuGet reads before any source, so a pack of the same version left in the
# machine's cache by an earlier run would shadow the feed in silence.
function Write-RestoreSettings {
    param([string]$Path)

    $named = @($Sources -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($named.Count -eq 0) {
        throw "-Sources named no NuGet source: '$Sources'"
    }

    $lines = foreach ($source in $named) {
        '    <add key="source{0}" value="{1}" />' -f ([array]::IndexOf($named, $source)), $source
    }

    Set-Content -LiteralPath $Path -Encoding utf8 -Value @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value="packages" />
  </config>
  <packageSources>
    <clear />
$($lines -join "`n")
  </packageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
"@
}

try {
    New-Item -ItemType Directory -Force -Path $Folder | Out-Null
    Write-RestoreSettings -Path (Join-Path $Folder 'nuget.config')
    foreach ($half in $halves) { Copy-Half -Half $half }

    $printed = & dotnet build $built --nologo 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "'dotnet build $built' exited $LASTEXITCODE : $($printed -join [System.Environment]::NewLine)"
    }
}
catch {
    ''
    "The sample mod's two packs could not be built: $_"
    exit 1
}

$packs = foreach ($half in $halves) { Join-Path $Folder "$half/bin/Debug/net10.0/pack" }

$missing = @($packs | Where-Object { -not (Test-Path -LiteralPath (Join-Path $_ 'pack.json')) })
if ($missing.Count -gt 0) {
    ''
    "The build left no pack in: $($missing -join ', ')"
    exit 1
}

"The sample mod's packs are laid out in:"
$packs | ForEach-Object { "  $_" }
exit 0
