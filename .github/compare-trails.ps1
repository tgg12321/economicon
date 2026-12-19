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
# -Required names the lines the comparison would otherwise be able to pass without. Identical files are
# identical whether or not a line was ever appended to them, so a producing step that stopped running would
# leave four trails that agree about nothing: every arrived file must carry each required line with a value.
# A line's value is whatever follows its name - under a key, as the fingerprint lines write it, or as the
# line's last field, as the pack-rules lines write it - and an empty key counts as no value. The hash itself
# must be there too, as the sixteen hexadecimal digits the engine writes a 64-bit value in, with or without
# the 0x prefix and in either case: under value= on a fingerprint line, as the last field on a pack-rules line. A line that kept its other fields but lost its
# hash agrees with the same line in every other trail and proves nothing.
#
#   pwsh -NoProfile -File .github/compare-trails.ps1 -Folder <downloads> -Expected 4 -Reference <file name>
#     [-Required <line name>,<line name>]
#
# Exit code 0 = every file is the same bytes and carries every required line, 1 = it is not, the wrong files
# arrived, or a required line is missing or has no value.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][int]$Expected,
    [Parameter(Mandatory)][string]$Reference,
    # One comma-separated string and not an array: pwsh -File hands a script every argument as one string,
    # so an array parameter would arrive as a single element whatever the caller wrote.
    [string]$Required = ''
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

$requiredLines = @($Required -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })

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

if ($requiredLines.Count -gt 0) {
    "Every trail must carry: $($requiredLines -join ', ')."
    foreach ($file in @($arrived | Where-Object Length -GT 0)) {
        $lines = [System.IO.File]::ReadAllLines($file.FullName)
        foreach ($name in $requiredLines) {
            # StartsWith and not -clike: a name is matched as text, so a wildcard character in one would
            # not quietly match a line it does not name.
            $line = $lines |
                Where-Object { $_.StartsWith("$name ", [System.StringComparison]::Ordinal) } |
                Select-Object -First 1
            if (-not $line) {
                $problems.Add(
                    "$($file.Name) does not carry $name. A trail missing it compares equal to another " +
                    'trail missing it, so the comparison would say nothing about that line.')
                continue
            }

            # What counts as a value, over both shapes a trail line has: the fingerprint lines carry theirs
            # under keys, the pack-rules lines end on theirs under no key. So the line must carry at least
            # one field after its name, and no key on it may be left empty.
            $fields = $line.Substring($name.Length).Trim()
            if (-not $fields -or $line -cmatch '(^|\s)[^\s=]+=(\s|$)') {
                $problems.Add("$($file.Name) carries $name with no value: $line")
            }

            # And the hash itself, not merely some field: a fingerprint line that lost its value= key still
            # names its packs and its content hash, and a pack-rules line that lost the world hash it ends on
            # still names its counts and its outcome. Either way the number that moves between machines is
            # gone from every trail alike, so they compare equal and prove nothing. Sixteen hexadecimal
            # digits is how both producers write a 64-bit value, in the two shapes they write it in: under
            # value= with the 0x and upper case the fingerprint lines print (ContentTrail.cs), or as the last
            # field in the lower case and no prefix the pack-rules lines print (TrailRow.cs). Either is
            # accepted on either shape, so a producer that changes its casing is not a red comparison.
            if (-not (($line -match '(^|\s)value=(0x)?[0-9a-fA-F]{16}(\s|$)') -or ($line -match '\s(0x)?[0-9a-fA-F]{16}$'))) {
                $problems.Add("$($file.Name) carries $name with no hash: $line")
            }
        }
    }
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
    "All $($arrived.Count) trails are the same bytes and carry every line that was required."
    exit 0
}

''
'The hash trails do not hold up:'
$problems | ForEach-Object { "  $_" }
exit 1
