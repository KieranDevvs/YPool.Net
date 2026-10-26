# Windows equivalent of run-traces.sh.
# Usage: .\run-traces.ps1 [-Out ..\physics] [-TimeoutSeconds 120]
# Requires a JDK 8+ (javac/java on PATH, or set $env:JAVA_HOME) and the legacy Java repo (ygames), found at
# $env:YPOOL_LEGACY_REPO or in a "ygames" folder next to this repo.
param([string]$Out = "$PSScriptRoot\..\physics", [int]$TimeoutSeconds = 120, [string[]]$Variants = @('po'))
$ErrorActionPreference = 'Stop'
$root  = (Resolve-Path "$PSScriptRoot\..\..").Path
$repo  = if ($env:YPOOL_LEGACY_REPO) { $env:YPOOL_LEGACY_REPO } else { Join-Path (Split-Path $root -Parent) 'ygames' }
if (-not (Test-Path "$repo\newyahoo\WEB-INF\src")) {
  throw "The legacy Java repo was not found at $repo - set `$env:YPOOL_LEGACY_REPO to your ygames checkout."
}
$repo  = (Resolve-Path $repo).Path
$build = "$PSScriptRoot\build"
$java  = if ($env:JAVA_HOME) { "$env:JAVA_HOME\bin\java.exe" } else { 'java' }
$javac = if ($env:JAVA_HOME) { "$env:JAVA_HOME\bin\javac.exe" } else { 'javac' }
Remove-Item -Recurse -Force $build -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$build\legacy", "$build\harness" | Out-Null
$legacy = Get-ChildItem -Recurse "$repo\newyahoo\WEB-INF\src" -Filter *.java | ForEach-Object FullName
$stubs  = Get-ChildItem -Recurse "$PSScriptRoot\stubs" -Filter *.java | ForEach-Object FullName
($legacy + $stubs) | ForEach-Object { '"' + ($_ -replace '\\','/') + '"' } | Set-Content "$build\legacy.txt"
& $javac -nowarn -encoding UTF-8 --release 8 -cp "$repo\lib\*" -d "$build\legacy" "@$build\legacy.txt"
if ($LASTEXITCODE -ne 0) { throw 'legacy compile failed' }
$h = Get-ChildItem -Recurse "$PSScriptRoot\src" -Filter *.java | ForEach-Object FullName
& $javac -nowarn --release 8 -cp "$build\legacy" -d "$build\harness" $h
if ($LASTEXITCODE -ne 0) { throw 'harness compile failed' }
$cp = "$build\legacy;$build\harness"
$scenarios = & $java -cp $cp harness.TraceMain --list 2>$null
foreach ($v in $Variants) {
  New-Item -ItemType Directory -Force "$Out\$v" | Out-Null
  foreach ($s in $scenarios) {
    $p = Start-Process -FilePath $java -ArgumentList "-Dvariant=$v","-Dscenario=$s","-cp",$cp,"harness.TraceMain",$Out -NoNewWindow -PassThru
    if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
      $p.Kill(); Add-Content "$Out\$v\$s.trace" "HANG timeout=${TimeoutSeconds}s"; Write-Host "HANG  $v/$s"
    } else { Write-Host "ok    $v/$s" }
  }
}
