# SPDX-License-Identifier: AGPL-3.0-only
# One measured run with $Threads cores kept busy beside it, so the planet is measured on a PC in use
# as the owner's is: the hitch the goal chases shows itself only under that load (progress.md, T1).
param([int]$Run, [int]$HitchOverMicroseconds, [int]$Threads = 12)
$jobs = 1..$Threads | ForEach-Object {
    Start-Job -ScriptBlock { $x = 0.0; while ($true) { for ($i = 0; $i -lt 200000; $i++) { $x += [Math]::Sqrt($i) } } }
}
try
{
    Start-Sleep -Seconds 10
    & "$PSScriptRoot/run.ps1" -Run $Run -HitchOverMicroseconds $HitchOverMicroseconds
}
finally
{
    $jobs | Stop-Job
    $jobs | Remove-Job -Force
}
