# SPDX-License-Identifier: AGPL-3.0-only
#
# The machines one run of the check workflow uses. Every run has Windows, Linux x64 and Linux ARM64; the last is
# the x64/ARM64 comparison (design section 5). macOS joins every night and in a run
# started by hand: hosted Macs are few, and first branches and then merges waited for one longer than for everything
# else (owner, 2026-12-22 and 2026-12-23). A fault only a Mac shows is seen within a day, not before a merge.
#
# `captures` is whether the machine renders the sample scene and so needs its reference pictures: the two
# x64 systems and the Mac. Linux ARM64 is here for the x64/ARM64 comparison of the engine's numbers and has no
# references of its own (work/m4-sample-ci/goal.md).
#
# On Windows and Linux the engine half's tests are shared by three machines of each system: the CLI's (gate-cli.slnf)
# and those of values and content (gate-values.slnf: Core, FloatMath, Content) in the check-part job, and every other
# project's (gate-rest.slnf) in the check job. With the last two on one machine, Linux ARM64 took 43 minutes over them
# in run 51255611062 (owner, 2026-12-22). GateSolutionTests holds the three filters to the whole solution.
#
# On Windows and Linux x64 the quality tests are the quality job's, so the check job runs the engine half here.
# The Mac runs both halves in its one job. macOS creates a GPU device only on a program's main thread, where no
# test runs, so its gate checks a solution filter that leaves the test projects that need a device out
# (work/m4-gpu-spike/questions.md, Q3); the render smoke step checks that macOS draws.
#
# The systems a run packs a download for are chosen here too, on the same rule and for the same reason: a
# packing job is twenty minutes of a runner, and the Mac's minutes cost ten times a Linux runner's, so the
# Mac packs on the events it joins the gate on (work/m7-release-build/progress.md, T5). The three jobs of a
# push run beside each other, so the second system adds no wall-clock time to a push at all.
#
#   ./.github/ci-machines.ps1 -EventName <GitHub event> [-Outputs <GITHUB_OUTPUT file>]
#
# Prints, and writes to -Outputs: check (the check job's matrix), parts (the check-part job's), systems (the
# multi-peer job's), trails (how many trail files the comparing job waits for: one per machine here and the
# native build's), codetrails (how many files it waits for of the comparisons only a build that loads mod
# code takes part in - the code pack's fingerprint and the sample mod's own trail: one per machine here and none
# from the native build, which refuses a pack that carries code at all), release (the release job's matrix) and
# builds (how many of those downloads the job that reports their numbers waits for).

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EventName,
    [string]$Outputs = ''
)

$ErrorActionPreference = 'Stop'

$machines = @(
    [ordered]@{ os = 'windows-latest'; trail = 'windows-x64'; tests = 'Engine'; captures = $true; 'gate-solution' = '.github/gate-rest.slnf' }
    [ordered]@{ os = 'ubuntu-latest'; trail = 'linux-x64'; tests = 'Engine'; captures = $true; 'gate-solution' = '.github/gate-rest.slnf' }
    [ordered]@{ os = 'ubuntu-24.04-arm'; trail = 'linux-arm64'; tests = 'Engine'; captures = $false; 'gate-solution' = '.github/gate-rest.slnf' }
)
$parts = foreach ($system in $machines.os) {
    foreach ($solution in 'gate-cli', 'gate-values') { [ordered]@{ os = $system; 'gate-solution' = ".github/$solution.slnf" } }
}

# The downloads of the run: the system to pack for, on the machine that packs it, and what that system calls
# a program. The extension and not the program's name - what a game's program is called is the workflow's,
# which names the project it packs too; what a program is called on a system is this script's.
$release = @(
    [ordered]@{ os = 'windows-latest'; system = 'win-x64'; extension = '.exe' }
    [ordered]@{ os = 'ubuntu-latest'; system = 'linux-x64'; extension = '' }
)

if ($EventName -cin 'schedule', 'workflow_dispatch') {
    $machines += [ordered]@{
        os = 'macos-latest'; trail = 'macos-arm64'; tests = 'All'; captures = $true
        'gate-solution' = '.github/macos-gate.slnf'
    }
    $release += [ordered]@{ os = 'macos-latest'; system = 'osx-arm64'; extension = '' }
}

$nativeBuilds = 1
$lines = @(
    "check=$(ConvertTo-Json -Compress -InputObject $machines)"
    "parts=$(ConvertTo-Json -Compress -InputObject @($parts))"
    "systems=$(ConvertTo-Json -Compress -InputObject @($machines.os))"
    "trails=$($machines.Count + $nativeBuilds)"
    "codetrails=$($machines.Count)"
    "release=$(ConvertTo-Json -Compress -InputObject $release)"
    "builds=$($release.Count)"
)
$lines
if ($Outputs) { $lines | Add-Content -LiteralPath $Outputs -Encoding utf8 }
