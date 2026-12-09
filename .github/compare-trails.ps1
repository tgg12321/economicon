# SPDX-License-Identifier: AGPL-3.0-only
#
# The comparing job's verdict: the hash trails the producing jobs uploaded must be the same bytes.
# Red unless exactly -Expected non-empty files arrived and every one of them matches -Reference byte for
# byte. Nothing is normalised: a carriage return, a space and an encoding difference are all differences,
# because the trail exists to catch exactly those (work/m1-ci-hash-compare/goal.md).
#
# It holds no list of sections and no list of files: it compares whatever arrived in -Folder, so a trail
# that grows a section, or a platform that starts uploading one, needs no change here.
#
#   pwsh -NoProfile -File .github/compare-trails.ps1 -Folder <downloads> -Expected 4 -Reference <file name>
#
# Exit code 0 = every file is the same bytes, 1 = they are not, or the wrong files arrived.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][int]$Expected,
    [Parameter(Mandatory)][string]$Reference
)

$ErrorActionPreference = 'Stop'

# Where the first differing byte falls: which line it is on (counting line feeds, as the trail writes them)
# and the whole of that line, so a reader of the log sees the operation the line names.
function Get-LineAround {
    param([byte[]]$Bytes, [int]$Index)

    $number = 1
    $start = 0
    for ($i = 0; $i -lt $Index; $i++) {
        if ($Bytes[$i] -eq 10) {
            $number++
            $start = $i + 1
        }
    }
    $end = $Bytes.Length
    for ($i = $start; $i -lt $Bytes.Length; $i++) {
        if ($Bytes[$i] -eq 10) {
            $end = $i
            break
        }
    }

    return @{
        Number = $number
        Text   = [System.Text.Encoding]::UTF8.GetString($Bytes, $start, $end - $start)
    }
}

# The first byte at which two files disagree, or -1 when they are the same bytes. When one file is a prefix
# of the other it is the byte the shorter one ran out at.
function Find-FirstDifference {
    param([byte[]]$Left, [byte[]]$Right)

    $shared = [Math]::Min($Left.Length, $Right.Length)
    for ($i = 0; $i -lt $shared; $i++) {
        if ($Left[$i] -ne $Right[$i]) { return $i }
    }

    return $(if ($Left.Length -eq $Right.Length) { -1 } else { $shared })
}

$arrived = @(Get-ChildItem -LiteralPath $Folder -File -Filter *.txt | Sort-Object -Property Name -CaseSensitive)

"Trails in $Folder :"
foreach ($file in $arrived) {
    "  {0}  {1} bytes  sha256 {2}" -f $file.Name, $file.Length, (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}

$problems = [System.Collections.Generic.List[string]]::new()

if ($arrived.Count -ne $Expected) {
    $names = if ($arrived.Count -gt 0) { ($arrived | ForEach-Object Name) -join ', ' } else { 'none' }
    $problems.Add("Expected $Expected trail files, $($arrived.Count) arrived: $names")
}

foreach ($file in @($arrived | Where-Object Length -EQ 0)) {
    $problems.Add("$($file.Name) is empty. An empty trail would make the comparison say nothing.")
}

$referenceFile = $arrived | Where-Object Name -CEQ $Reference | Select-Object -First 1
if (-not $referenceFile) {
    $problems.Add("The reference trail $Reference did not arrive, so there is nothing to compare against.")
}
else {
    $referenceBytes = [System.IO.File]::ReadAllBytes($referenceFile.FullName)
    $referenceHash = (Get-FileHash -LiteralPath $referenceFile.FullName -Algorithm SHA256).Hash
    "Comparing every other trail against $Reference (sha256 $referenceHash)."

    foreach ($file in @($arrived | Where-Object { $_.Name -cne $Reference -and $_.Length -gt 0 })) {
        $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
        $at = Find-FirstDifference -Left $referenceBytes -Right $bytes
        if ($at -lt 0) {
            "  $($file.Name) is the same bytes."
            continue
        }

        $here = Get-LineAround -Bytes $bytes -Index $at
        $there = Get-LineAround -Bytes $referenceBytes -Index $at
        $problems.Add("$($file.Name) differs from $Reference at line $($there.Number), byte $at.")
        $problems.Add("  $Reference has : $($there.Text)")
        $problems.Add("  $($file.Name) has : $($here.Text)")
    }
}

if ($problems.Count -eq 0) {
    "All $($arrived.Count) trails are the same bytes."
    exit 0
}

''
'The hash trails do not agree:'
$problems | ForEach-Object { "  $_" }
exit 1
