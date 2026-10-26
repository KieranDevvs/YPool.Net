# Runs the original Java applet against the YPool server, recording the session.
#
#   YPool.Server  game protocol on 127.0.0.1:12998 (12998, so it can run next to Tomcat's 11998)
#                 and the account endpoints on http://127.0.0.1:5080
#   CaptureProxy  127.0.0.1:21999 -> 12998, recording to ..\..\baselines\protocol\csharp_session_<time>.ycap
#   two appletviewer clients (pool_csharp.html, pool_csharp_player2.html)
#
# Prerequisites:
#   - a database: PostgreSQL on localhost:5432 (user postgres / password postgres, or set
#     $env:ConnectionStrings__PostgreSql), or another one with $env:Database__Provider = 'SqlServer' / 'Sqlite';
#   - the .NET 10 SDK, a JDK 8 (appletviewer) and Java 11+;
#   - the legacy Java repo (ygames) with newyahoo\client.jar built (its tools\deploy\redeploy.cmd). It is found at
#     $env:YPOOL_LEGACY_REPO, or in a "ygames" folder next to this repo.
# The database "ypool" is created on first start. It starts empty: use "Register" in the applet to create the two
# players.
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
function Wait-Port($port, $what, $proc) {
  for ($i = 0; $i -lt 120; $i++) {
    if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { return }
    if ($proc.HasExited) { throw "$what exited during startup - see its window/log." }
    Start-Sleep -Milliseconds 500
  }
  throw "$what did not start listening on port $port."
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
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'dotnet (the .NET 10 SDK) is not on PATH.' }
if (-not (Test-Path "$repo\newyahoo\client.jar")) { throw "$repo\newyahoo\client.jar is missing - run tools\deploy\redeploy.cmd in the legacy repo first." }
$usesPostgres = (-not $env:Database__Provider) -or ($env:Database__Provider -match '^\s*(postgres|postgresql|pg|pgsql|npgsql)\s*$')
if ($usesPostgres -and -not $env:ConnectionStrings__YPool -and -not $env:ConnectionStrings__PostgreSql) {
  $pg = Get-NetTCPConnection -State Listen -LocalPort 5432 -ErrorAction SilentlyContinue
  if (-not $pg) { throw 'Nothing is listening on port 5432 - install/start PostgreSQL (or set $env:ConnectionStrings__PostgreSql).' }
  # Ask for the PostgreSQL login (kept in this window only; the server inherits it).
  $pgUser = Read-Host 'PostgreSQL user [postgres]'
  if (-not $pgUser) { $pgUser = 'postgres' }
  $secure = Read-Host "Password for PostgreSQL user $pgUser" -AsSecureString
  $pgPass = [System.Net.NetworkCredential]::new('', $secure).Password
  $env:ConnectionStrings__PostgreSql = "Host=localhost;Port=5432;Database=ypool;Username=$pgUser;Password='$($pgPass.Replace("'", "''"))'"
  Write-Host 'Tip: set $env:ConnectionStrings__PostgreSql yourself to skip these questions.'
}
foreach ($port in 5080, 12998, 21999) {
  if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw "Port $port is already in use." }
}

Write-Host 'Building the server...'
& dotnet build "$root\src\Server" -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Build of YPool.Server failed.' }

$logs = "$here\logs"; New-Item -ItemType Directory -Force $logs | Out-Null
$server = Start-Process -FilePath dotnet -ArgumentList "`"$root\src\Server\bin\Release\net10.0\YPool.Server.dll`"",'--Server:Port','12998','--Server:BindAddress','127.0.0.1','--Urls','http://127.0.0.1:5080' -PassThru -RedirectStandardOutput "$logs\server.log" -RedirectStandardError "$logs\server.err.log" -WindowStyle Hidden
$proxy = $null
try {
  Wait-Port 12998 'YPool.Server' $server
  Wait-Port 5080 'YPool.Server (HTTP)' $server
  Write-Host "The server is up (log in $logs)."

  $outDir = "$root\baselines\protocol"; New-Item -ItemType Directory -Force $outDir | Out-Null
  $out = Join-Path $outDir ("csharp_session_{0:yyyyMMdd_HHmmss}.ycap" -f (Get-Date))
  $proxy = Start-Process -FilePath $java -ArgumentList "`"$root\baselines\capture\CaptureProxy.java`"",'21999','127.0.0.1','12998',"`"$out`"" -PassThru -WindowStyle Minimized
  Start-Sleep -Seconds 3

  $policy = "$repo\ny\pool.policy"
  $page1 = New-AppletPage "$here\pool_csharp.html" $logs
  $page2 = New-AppletPage "$here\pool_csharp_player2.html" $logs
  # The applet resolves ldict_url (yog/...) against the working directory, so run from newyahoo\.
  $p1 = Start-Process -FilePath $applet -ArgumentList "-J-Djava.security.policy=`"$policy`"","`"$page1`"" -WorkingDirectory "$repo\newyahoo" -PassThru
  Start-Sleep -Seconds 4
  $p2 = Start-Process -FilePath $applet -ArgumentList "-J-Djava.security.policy=`"$policy`"","`"$page2`"" -WorkingDirectory "$repo\newyahoo" -PassThru

  Write-Host ''
  Write-Host 'Two Pool clients are open, talking to the C# server. Please:'
  Write-Host '  1. In each window use Register to create a player (the C# database starts empty), then log in.'
  Write-Host '  2. Player 1: create a table (8-ball). Player 2: join it and sit.'
  Write-Host '  3. Chat in the room and at the table.'
  Write-Host '  4. Play a few shots each: the break, a pot, a scratch (ball in hand), a foul.'
  Write-Host '  5. Resign or finish, stand up, leave the table, close both windows.'
  Write-Host ''
  Write-Host 'Waiting for both clients to close...'
  Wait-Process -Id $p1.Id, $p2.Id -ErrorAction SilentlyContinue
  Start-Sleep -Seconds 1
  Write-Host "Done. Recording saved: $out"
}
finally {
  if ($proxy) { Stop-Process -Id $proxy.Id -ErrorAction SilentlyContinue }
  Stop-Process -Id $server.Id -ErrorAction SilentlyContinue
}
Read-Host 'Press Enter to close'
