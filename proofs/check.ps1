<#
.SYNOPSIS
Checks the proofs: that Kernel.dfy is what the C# kernel gives, that every proof holds, and that nothing is assumed.
.EXAMPLE
./proofs/check.ps1 -Dafny C:\tools\dafny\Dafny.exe -Seeds 1,2,3
#>
[CmdletBinding()]
param(
    # Dafny 4.11.0; by default the one on the PATH.
    [string] $Dafny = 'dafny',
    # The solver's starting points. A sound proof holds from each.
    [int[]] $Seeds = @(1),
    # Just these files, by name; all of them by default.
    [string[]] $Only = @(),
    # Seconds for one lemma.
    [int] $Limit = 120,
    [int] $Cores = [Math]::Max(1, [int]([Environment]::ProcessorCount / 2)),
    # Writes Kernel.dfy afresh from the C# instead of comparing the two.
    [switch] $Translate
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
function claude-progress { if ($env:CLAUDE_PROGRESS_PS1) { & $env:CLAUDE_PROGRESS_PS1 @args } }

if (-not (Get-Command $Dafny -ErrorAction SilentlyContinue)) {
    throw "Dafny isn't at '$Dafny'. Get the 4.11.0 zip from https://github.com/dafny-lang/dafny/releases/tag/v4.11.0 and pass -Dafny <path to Dafny.exe>."
}

$failed = [System.Collections.Generic.List[string]]::new()
$kernel = Join-Path $PSScriptRoot 'Kernel.dfy'

# 1. The translation.
$made = $Translate ? $kernel : (Join-Path ([System.IO.Path]::GetTempPath()) "Kernel-$PID.dfy")
& dotnet run --project (Join-Path $PSScriptRoot '../tools/YPool.ProofTranslator') -c Release -- (Join-Path $PSScriptRoot '../src/Common/Pool/Kernel') $made
if ($LASTEXITCODE -ne 0) { throw 'The kernel could not be translated.' }

if (-not $Translate) {
    $same = (Get-Content -Raw $made) -replace "`r`n", "`n" -ceq ((Get-Content -Raw $kernel) -replace "`r`n", "`n")
    Remove-Item $made
    if (-not $same) { $failed.Add('Kernel.dfy is not what the C# gives now: run this with -Translate') }
}

# 2. The proofs. Dafny checks a file's own lemmas only when that file is the one it is given.
$files = Get-ChildItem $PSScriptRoot -Filter *.dfy | Where-Object { $Only.Count -eq 0 -or $Only -contains $_.BaseName } | Sort-Object Name
$total = $files.Count * $Seeds.Count
$done = 0

foreach ($seed in $Seeds) {
    foreach ($file in $files) {
        claude-progress -n proofs "$done/$total" "$($file.BaseName), seed $seed"
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        $output = & $Dafny verify --cores $Cores --verification-time-limit $Limit --boogie "/randomSeed:$seed" $file.FullName 2>&1 | ForEach-Object { "$_" }
        $ended = $LASTEXITCODE
        $summary = $output | Where-Object { $_ -match 'verifier finished' } | Select-Object -Last 1
        $holds = $ended -eq 0 -and $summary -match ' 0 errors' -and $summary -notmatch 'time out'
        '{0,-20} seed {1,-3} {2,4:0} s  {3}' -f $file.BaseName, $seed, $clock.Elapsed.TotalSeconds, ($holds ? 'proved' : 'FAILED')

        if (-not $holds) {
            $failed.Add("$($file.BaseName), seed $seed")
            $output | Where-Object { $_ -match 'Error|Warning' } | Select-Object -First 10
        }

        $done++
    }
}

# 3. Nothing assumed.
foreach ($file in $files) {
    $audit = & $Dafny audit $file.FullName 2>&1 | ForEach-Object { "$_" }
    $words = Select-String -Path $file.FullName -Pattern '^(?!\s*//).*(\bassume\b|\{:axiom\}|\{:verify false\}|\{:extern|\{:only\})'
    if (-not ($audit -match ' 0 findings') -or $words) { $failed.Add("$($file.BaseName) assumes something") }
}

if ($failed.Count -ne 0) {
    claude-progress -n proofs fail "$($failed.Count) failed"
    "`nFAILED:"
    $failed
    exit 1
}

claude-progress -n proofs done
"`nAll proofs hold."
