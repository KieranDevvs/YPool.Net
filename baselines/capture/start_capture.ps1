# One-click protocol capture against the original Java Pool server.
# Prerequisites: the legacy stack from the legacy Java repo (ygames) is running (MySQL + Tomcat with the
# newyahoo/ny webapps deployed, Pool listening on 11998) and newyahoo\client.jar has been built (its
# tools\deploy\redeploy.cmd). The legacy repo is found at $env:YPOOL_LEGACY_REPO, or in a "ygames" folder next to
# this repo.
# Starts the recording proxy plus two appletviewer clients (marsh8472 and player2).
# Recording goes to ..\protocol\pool_session_<timestamp>.ycap.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = (Resolve-Path "$here\..\..").Path
$repo = if ($env:YPOOL_LEGACY_REPO) { $env:YPOOL_LEGACY_REPO } else { Join-Path (Split-Path $root -Parent) 'ygames' }
if (-not (Test-Path "$repo\newyahoo")) {
  throw "The legacy Java repo was not found at $repo - set `$env:YPOOL_LEGACY_REPO to your ygames checkout."
}
$repo = (Resolve-Path $repo).Path

function Find-Exe($name, [scriptblock]$ok) {
  $cands = @()
  $cands += Get-ChildItem "$env:USERPROFILE\.jdks\*\bin\$name.exe" -ErrorAction SilentlyContinue | ForEach-Object FullName
  foreach ($root in 'C:\Program Files\Java','C:\Program Files\Eclipse Adoptium','C:\Program Files\Zulu','C:\Program Files\Amazon Corretto','C:\Program Files\Microsoft') {
    $cands += Get-ChildItem "$root\*\bin\$name.exe" -ErrorAction SilentlyContinue | ForEach-Object FullName
  }
  $w = Get-Command $name -ErrorAction SilentlyContinue; if ($w) { $cands += $w.Source }
  foreach ($c in $cands) { if (& $ok $c) { return $c } }
  return $null
}
function Java-Major($exe) {
  $v = (& cmd /c "`"$exe`" -version 2>&1") -join ' '
  if ($v -match 'version "1\.(\d+)') { return [int]$Matches[1] }
  if ($v -match 'version "(\d+)') { return [int]$Matches[1] }
  return 0
}
# Writes a copy of an applet page whose codebase points at the legacy repo's newyahoo\ folder.
function New-AppletPage($template, $dir) {
  $codebase = 'file:///' + ("$repo\newyahoo\" -replace '\\', '/' -replace ' ', '%20')
  $page = Join-Path $dir (Split-Path $template -Leaf)
  (Get-Content $template -Raw) -replace 'codebase="[^"]*"', "codebase=`"$codebase`"" | Set-Content $page -Encoding ASCII
  return $page
}

$applet = Find-Exe 'appletviewer' { param($p) $true }
$java   = Find-Exe 'java' { param($p) (Java-Major $p) -ge 11 }
if (-not $applet) { throw 'appletviewer.exe not found (needs a JDK 8 in ~\.jdks or C:\Program Files\...).' }
if (-not $java)   { throw 'No Java 11+ java.exe found to run the capture proxy.' }
if (-not (Test-Path "$repo\newyahoo\client.jar")) { throw "$repo\newyahoo\client.jar is missing - run tools\deploy\redeploy.cmd in the legacy repo first." }
$listening = Get-NetTCPConnection -State Listen -LocalPort 11998 -ErrorAction SilentlyContinue
if (-not $listening) { throw 'Nothing is listening on port 11998 - start Tomcat (with MySQL) first.' }

$outDir = "$here\..\protocol"; New-Item -ItemType Directory -Force $outDir | Out-Null
$out = Join-Path $outDir ("pool_session_{0:yyyyMMdd_HHmmss}.ycap" -f (Get-Date))
Write-Host "appletviewer: $applet"; Write-Host "java: $java"; Write-Host "recording to: $out"

$proxy = Start-Process -FilePath $java -ArgumentList "`"$here\CaptureProxy.java`"",'21998','127.0.0.1','11998',"`"$out`"" -PassThru -WindowStyle Minimized
Start-Sleep -Seconds 3
$policy = "$repo\ny\pool.policy"
$pages = Join-Path ([System.IO.Path]::GetTempPath()) 'ypool-capture'; New-Item -ItemType Directory -Force $pages | Out-Null
$page1 = New-AppletPage "$here\pool_capture.html" $pages
$page2 = New-AppletPage "$here\pool_capture_player2.html" $pages
# The applet resolves ldict_url (yog/...) against the working directory, so run from newyahoo\.
$p1 = Start-Process -FilePath $applet -ArgumentList "-J-Djava.security.policy=`"$policy`"","`"$page1`"" -WorkingDirectory "$repo\newyahoo" -PassThru
Start-Sleep -Seconds 4
$p2 = Start-Process -FilePath $applet -ArgumentList "-J-Djava.security.policy=`"$policy`"","`"$page2`"" -WorkingDirectory "$repo\newyahoo" -PassThru

Write-Host ''
Write-Host 'Two Pool clients are open. Please, in this order:'
Write-Host '  1. In both windows join the room if asked (Beginner Lounge).'
Write-Host '  2. Player 1: create a table (8-ball). Player 2: join it and sit.'
Write-Host '  3. Send a chat message from each player (room chat and table chat).'
Write-Host '  4. Play a few shots each: the break, a normal pot, a scratch (cue ball in hand) and a foul.'
Write-Host '  5. One player resigns (or finish the game), then stand up and leave the table.'
Write-Host '  6. Close both applet windows.'
Write-Host ''
Write-Host 'Waiting for both clients to close...'
Wait-Process -Id $p1.Id, $p2.Id -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Stop-Process -Id $proxy.Id -ErrorAction SilentlyContinue
Write-Host "Done. Recording saved: $out"
Read-Host 'Press Enter to close'
