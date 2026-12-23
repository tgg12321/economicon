# SPDX-License-Identifier: AGPL-3.0-only
#
# The machines one run of the check workflow uses. Every run has Windows, Linux x64 and Linux ARM64; the last is
# the x64/ARM64 comparison (design section 5). macOS joins on main, which is after every merge and every night,
# and in a run started by hand: hosted Macs are few, and a branch waited for one longer than for everything else
# (owner, 2026-12-22).
#
# On Windows and Linux the CLI's tests, close to half of all test time, have a machine of their own (gate-cli.slnf in
# the check-cli job), and the check job runs every other project (gate-rest.slnf): one machine took twice as long
# (owner, 2026-12-22). GateSolutionTests holds the two filters to the whole solution.
#
# On Windows and Linux x64 the quality tests are the quality job's, so the check job runs the engine half here.
# The Mac runs both halves in its one job. macOS creates a GPU device only on a program's main thread, where no
# test runs, so its gate checks a solution filter that leaves the test projects that need a device out
# (work/m4-gpu-spike/questions.md, Q3); the render smoke step checks that macOS draws.
#
#   ./.github/ci-machines.ps1 -Ref <git ref> -EventName <GitHub event> [-Outputs <GITHUB_OUTPUT file>]
#
# Prints, and writes to -Outputs: check (the check job's matrix), split (the check-cli job's), systems (the
# multi-peer job's) and trails (how many trail files the comparing job waits for: one per machine here and the
# native build's).

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Ref,
    [Parameter(Mandatory)][string]$EventName,
    [string]$Outputs = ''
)

$ErrorActionPreference = 'Stop'

$machines = @(
    [ordered]@{ os = 'windows-latest'; trail = 'windows-x64'; tests = 'Engine'; 'gate-solution' = '.github/gate-rest.slnf' }
    [ordered]@{ os = 'ubuntu-latest'; trail = 'linux-x64'; tests = 'Engine'; 'gate-solution' = '.github/gate-rest.slnf' }
    [ordered]@{ os = 'ubuntu-24.04-arm'; trail = 'linux-arm64'; tests = 'Engine'; 'gate-solution' = '.github/gate-rest.slnf' }
)
$splitSystems = @($machines.os)
if ($Ref -ceq 'refs/heads/main' -or $EventName -ceq 'workflow_dispatch') {
    $machines += [ordered]@{
        os = 'macos-latest'; trail = 'macos-arm64'; tests = 'All'; 'gate-solution' = '.github/macos-gate.slnf'
    }
}

$nativeBuilds = 1
$lines = @(
    "check=$(ConvertTo-Json -Compress -InputObject $machines)"
    "split=$(ConvertTo-Json -Compress -InputObject $splitSystems)"
    "systems=$(ConvertTo-Json -Compress -InputObject @($machines.os))"
    "trails=$($machines.Count + $nativeBuilds)"
)
$lines
if ($Outputs) { $lines | Add-Content -LiteralPath $Outputs -Encoding utf8 }
