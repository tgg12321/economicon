# SPDX-License-Identifier: AGPL-3.0-only
#
# Runs one test by itself and says how long it took, for check.ps1.
#
#   . scripts/timed-alone.ps1
#   $alone = Measure-TestAlone $trx $result '5m'   # an element of a .trx file, and the file it is in
#   $alone.Seconds    # what it took by itself; null where that run did not pass it
#   $alone.Problem    # why there is no time: it failed, or no result of its name came back
#
# The gate starts every test program at once, and a test beside eight starting programs measures the crowd: a test
# that takes 0.3 s by itself was seen to take 5 s there, on a PC no other program was using.

function Measure-TestAlone([xml]$Trx, $Result, [string]$HangTimeout) {
    $test = @($Trx.TestRun.TestDefinitions.UnitTest | Where-Object { $_.id -eq $Result.testId })[0].TestMethod
    # The class and the method, each without the arguments of its case: a filter reads their brackets and commas as
    # its own. The method's other cases may run along with it, and the one that was slow is picked out by its name.
    $class = $test.className -replace '\(.*$', ''
    $method = $test.name -replace '\(.*$', ''
    $results = Join-Path ([System.IO.Path]::GetTempPath()) "econ-alone-$([guid]::NewGuid().ToString('N'))"
    try {
        $null = dotnet test $test.codeBase --nologo --logger 'trx;LogFileName=alone.trx' --results-directory $results `
            --filter "FullyQualifiedName~$class&FullyQualifiedName~.$method" --blame-hang-timeout $HangTimeout 2>&1
        $file = Join-Path $results 'alone.trx'
        if (-not (Test-Path -LiteralPath $file)) { return @{ Seconds = $null; Problem = 'run by itself it left no result' } }
        [xml]$again = Get-Content -LiteralPath $file -Raw
        $same = @($again.TestRun.Results.UnitTestResult | Where-Object { $_.testId -eq $Result.testId })
        if ($same.Count -ne 1) { return @{ Seconds = $null; Problem = 'run by itself it left no result' } }
        if ($same[0].outcome -ne 'Passed') { return @{ Seconds = $null; Problem = "run by itself it did not pass ($($same[0].outcome))" } }
        @{ Seconds = [TimeSpan]::Parse($same[0].duration).TotalSeconds; Problem = '' }
    }
    finally { Remove-Item -LiteralPath $results -Recurse -Force -ErrorAction SilentlyContinue }
}
