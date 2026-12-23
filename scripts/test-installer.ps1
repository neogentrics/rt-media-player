# Proves the Windows installers and updates on a real Windows computer (CI runs it).
# Two installs are proved, as both exist in the world:
#   Old: ReconTowers.ReconMediaPlayer, what the alphas up to 0.1.0-alpha.4 installed. It must
#        update IN PLACE: same folder, same program name, shortcuts and "Open with" still work.
#   New: ReconTowers.RTMediaPlayer, what a fresh download installs.
# Both are installed at once and both must start. The new one is also played, updated to a newer
# test build and then to a plain 1.0.0, checked to leave a later test build alone, and
# uninstalled. Settings and the queue must survive all of it.
# Nothing is published. It installs and uninstalls the app for the current person, so don't run
# it on a computer where you use the app.
param(
  [Parameter(Mandatory)] [string] $Publish,   # the folder "dotnet publish" made
  [Parameter(Mandatory)] [string] $Output,    # gets the installer of the first build
  [string] $First = '0.1.0-alpha.0.1'
)
$ErrorActionPreference = 'Stop'

# Only where this computer is one the app refuses (the CI runners are Windows Server): without the
# override a fresh copy says why and goes no further.
$kind = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').InstallationType
if ($kind -like 'Server*') {
  $allowed = $env:RMP_ALLOW_UNSUPPORTED_OS
  $data = $env:RMP_DATA_DIR
  $env:RMP_ALLOW_UNSUPPORTED_OS = ''
  $env:RMP_DATA_DIR = Join-Path ([IO.Path]::GetTempPath()) "rmp-os-$([guid]::NewGuid().ToString('N'))"
  $said = "$env:RMP_DATA_DIR.txt"
  $app = Start-Process (Join-Path $Publish 'RTMediaPlayer.exe') -PassThru -RedirectStandardError $said
  Start-Sleep -Seconds 20
  if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
  $env:RMP_ALLOW_UNSUPPORTED_OS = $allowed
  $env:RMP_DATA_DIR = $data
  if (-not (Select-String -Path $said -Pattern 'Unsupported system:' -Quiet)) { throw 'An unsupported Windows was not refused' }
  Write-Host 'On this Windows Server a fresh copy refuses and says why.'
}

function Describe([string] $id, [string] $exe) {
  $install = Join-Path $env:LOCALAPPDATA $id
  @{ Id = $id; Install = $install; Exe = Join-Path $install "current\$exe"; Process = [IO.Path]::GetFileNameWithoutExtension($exe) }
}
$new = Describe 'ReconTowers.RTMediaPlayer' 'RTMediaPlayer.exe'
$old = Describe 'ReconTowers.ReconMediaPlayer' 'ReconMediaPlayer.exe'
$feed = Join-Path $env:RUNNER_TEMP 'rmp-feed'
$settings = Join-Path $env:APPDATA 'ReconMediaPlayer\settings.json'
$found = Join-Path $env:APPDATA 'Recon Towers\app-link\installed\rt-media-player.json'
$offer = 'HKCU:\Software\Classes\.mp3\OpenWithProgids'
$assoc = 'HKCU:\Software\Classes\ReconMediaPlayer.Audio\shell\open\command'

function Pack([string] $version) {
  & "$PSScriptRoot/pack.ps1" -Publish $Publish -Version $version -Output $feed -KeepLegacySetup
}

function Installed($app) {
  $manifest = Join-Path $app.Install 'current\sq.version'
  if (-not (Test-Path $manifest)) { return $null }
  try { return ([xml](Get-Content $manifest -Raw)).package.metadata.version } catch { return $null }
}

function WaitFor([scriptblock] $condition, [string] $what) {
  for ($i = 0; $i -lt 120; $i++) {
    if (& $condition) { return }
    Start-Sleep -Seconds 1
  }
  foreach ($app in $new, $old) {
    if (Test-Path $app.Install) { Get-ChildItem $app.Install -Recurse -Filter *.log | ForEach-Object { Get-Content $_ -Tail 60 } }
  }
  throw "Timed out waiting for $what (new: $(Installed $new), old: $(Installed $old))"
}

function Update($app, [string] $expected) {
  $env:RMP_UPDATE_FEED = $feed
  Start-Process $app.Exe -ArgumentList '--update' -Wait
  WaitFor { (Installed $app) -eq $expected } "the update of $($app.Id) to $expected"
  Start-Sleep -Seconds 5   # let the updater finish and let go
}

function Stop($app) { Get-Process $app.Process -ErrorAction SilentlyContinue | Stop-Process -Force }

# Starts it, sees its window, closes it by hand.
function Starts($app) {
  $p = Start-Process $app.Exe -PassThru
  WaitFor { $p.Refresh(); $p.HasExited -or $p.MainWindowHandle -ne 0 } "the window of $($app.Id)"
  if ($p.HasExited) { throw "$($app.Id) stopped by itself with code $($p.ExitCode)" }
  Start-Sleep -Seconds 5
  if (-not $p.CloseMainWindow()) { throw 'The window would not close' }
  if (-not $p.WaitForExit(30000)) { throw 'The app did not exit' }
}

function Offered { (Test-Path $offer) -and ((Get-Item $offer).Property -contains 'ReconMediaPlayer.Audio') }

# "Open with" must name a program that is there, whichever install registered it last.
function AssociationWorks {
  if (-not (Test-Path $assoc)) { return $false }
  $command = (Get-ItemProperty $assoc).'(default)'
  return $command -match '^"([^"]+)"' -and (Test-Path $Matches[1])
}

# The file the other Recon apps look for, saying where an app is.
function Announced($app) {
  if (-not (Test-Path $found)) { return $false }
  try { $said = Get-Content $found -Raw | ConvertFrom-Json } catch { return $false }
  return $said.id -eq 'rt-media-player' -and $said.protocol -eq 1 -and $said.version -and (Test-Path $said.launch)
}

# A shortcut (Start menu or desktop) that starts this app.
function Shortcuts($app) {
  $shell = New-Object -ComObject WScript.Shell
  $places = @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('DesktopDirectory'))
  $places | Where-Object { Test-Path $_ } | ForEach-Object { Get-ChildItem $_ -Filter *.lnk -ErrorAction SilentlyContinue } |
    Where-Object { $shell.CreateShortcut($_.FullName).TargetPath -eq $app.Exe }
}

function QueueKept {
  $saved = Get-Content $settings -Raw | ConvertFrom-Json
  if ($saved.Queue.Items[0].Title -ne 'Kept through updates' -or $saved.Volume -ne 37) {
    throw "The settings or the queue were lost: $(Get-Content $settings -Raw)"
  }
}

function WriteQueue {
  @'
{ "Volume": 37, "CheckUpdates": false,
  "Queue": { "Items": [ { "Path": "C:\\nowhere\\song.mp3", "Title": "Kept through updates", "Problem": 0 } ],
             "Current": 0, "Position": 12, "Duration": 60 } }
'@ | Set-Content $settings -Encoding utf8
}

# ---- The old install, as an existing alpha user has it

Pack $First
New-Item -ItemType Directory -Force $Output | Out-Null
Copy-Item (Join-Path $feed 'ReconTowers.RTMediaPlayer-win-Setup.exe') (Join-Path $Output 'RTMediaPlayer-Setup.exe')
$oldSetup = Join-Path $env:RUNNER_TEMP 'old-Setup.exe'
$newSetup = Join-Path $env:RUNNER_TEMP 'new-Setup.exe'
Copy-Item (Join-Path $feed 'ReconTowers.ReconMediaPlayer-win-Setup.exe') $oldSetup
Copy-Item (Join-Path $feed 'ReconTowers.RTMediaPlayer-win-Setup.exe') $newSetup

Write-Host "== Install the old one, $First (the folder an alpha has)"
Start-Process $oldSetup -ArgumentList '--silent' -Wait
WaitFor { (Installed $old) -eq $First -and (Test-Path $old.Exe) } 'the old install'
WaitFor { Offered } 'the Open With entry'
Start-Sleep -Seconds 5
Stop $old
if (-not (Shortcuts $old)) { throw 'The old install has no shortcut' }
New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
WriteQueue
Starts $old
QueueKept

# ---- It updates in place. Done before the new one is installed: both are titled "RT Media
# Player", so they share a shortcut name, and the one installed or updated last owns it.

Write-Host '== The old install updates in place to a newer build'
Pack '0.1.0-alpha.1'
Update $old '0.1.0-alpha.1'
if (-not (Test-Path $old.Exe)) { throw 'The old install lost its program, or moved' }
$kept = @(Shortcuts $old)
if ($kept.Count -lt 1) { throw 'The old install lost its shortcut' }
Write-Host "Shortcuts for the old install: $(($kept | ForEach-Object Name) -join ', ')"
Starts $old
QueueKept
if (-not (AssociationWorks)) { throw 'Open With names a program that is not there after the update in place' }
if (-not (Announced $old)) { throw 'The installed file is missing or wrong after the update in place' }

# ---- A fresh download, beside it

Write-Host "== Install the new one, $First, beside it"
Start-Process $newSetup -ArgumentList '--silent' -Wait
WaitFor { (Installed $new) -eq $First -and (Test-Path $new.Exe) } 'the new install'
Start-Sleep -Seconds 5
Stop $new
if ($new.Install -eq $old.Install) { throw 'The two installs share a folder' }
if ((Installed $old) -ne '0.1.0-alpha.1') { throw 'Installing the new one changed the old one' }
if (-not (Shortcuts $new)) { throw 'The new install has no shortcut' }

# The licences travel with the installed app.
$texts = @(Get-ChildItem "$PSScriptRoot/../licenses" -Filter *.txt | ForEach-Object { "licenses\$($_.Name)" })
$texts += 'LICENSE', 'THIRD_PARTY_NOTICES.md', 'licenses\dotnet-LICENSE.txt', 'licenses\dotnet-THIRD-PARTY-NOTICES.txt'
$missing = @($texts | Where-Object { -not (Test-Path (Join-Path $new.Install "current\$_")) })
if ($missing) { throw "Not installed: $($missing -join ', ')" }
Write-Host "$($texts.Count) licence and notice files installed"

# Opened the way "Open with" does it. The app notes its place every few seconds, and notes zero
# unless the engine is playing, so a place past the start means it really plays.
Write-Host '== The new install plays a file'
$clip = Join-Path $env:RUNNER_TEMP 'rmp-clip.mp4'
ffmpeg -hide_banner -loglevel error -y -f lavfi -i testsrc=size=320x240:rate=25 `
  -f lavfi -i sine=frequency=440 -t 60 -c:v mpeg4 -c:a aac $clip
if ($LASTEXITCODE -ne 0) { throw 'ffmpeg could not make the test clip' }
# No looking for updates, or a real release newer than this test build would be installed.
'{ "CheckUpdates": false }' | Set-Content $settings -Encoding utf8
function Place {
  try {
    $queue = (Get-Content $settings -Raw | ConvertFrom-Json).Queue
    if ($queue.Items[$queue.Current].Path -eq $clip) { return $queue.Position }
  } catch { }
  return 0
}
$app = Start-Process $new.Exe -ArgumentList "`"$clip`"" -PassThru
try {
  WaitFor { (Place) -gt 3 } 'the position to move'
} catch {
  Get-Content $settings -Raw
  throw
}
Write-Host "Playing: $(Place) seconds in"
$app.Refresh()
if (-not $app.CloseMainWindow()) { throw 'The window would not close' }
if (-not $app.WaitForExit(30000)) { throw 'The app did not exit' }
Remove-Item $clip

WriteQueue
Write-Host '== Both installs start, keep their place and close'
Starts $old
Starts $new
QueueKept
if (-not (AssociationWorks)) { throw 'Open With names a program that is not there' }
if (-not (Announced $new)) { throw 'The installed file is missing or wrong' }

Write-Host '== The new install updates to a newer test build'
Update $new '0.1.0-alpha.1'
Starts $new
QueueKept

Write-Host '== Both update to 1.0.0'
Pack '1.0.0'
Update $new '1.0.0'
QueueKept
Update $old '1.0.0'
if (-not (Test-Path $old.Exe)) { throw 'The old install lost its program, or moved' }
Starts $old
QueueKept

Write-Host '== 1.0.0 is not offered a later test build'
Pack '1.1.0-alpha.1'
foreach ($app in $new, $old) {
  Start-Process $app.Exe -ArgumentList '--update' -Wait
}
Start-Sleep -Seconds 15
if ((Installed $new) -ne '1.0.0' -or (Installed $old) -ne '1.0.0') {
  throw "A test build was installed over a normal release: new $(Installed $new), old $(Installed $old)"
}
if (-not (Offered)) { throw 'The Open With entry was lost in updating' }
if (-not (Announced $new)) { throw 'The installed file is missing or wrong after updating' }

Write-Host '== Uninstall both'
Start-Process (Join-Path $new.Install 'Update.exe') -ArgumentList 'uninstall', '--silent' -Wait
WaitFor { -not (Test-Path $new.Exe) } 'the uninstall of the new one'
if (-not (Test-Path $old.Exe)) { throw 'Uninstalling the new one removed the old one' }
Starts $old
Start-Process (Join-Path $old.Install 'Update.exe') -ArgumentList 'uninstall', '--silent' -Wait
WaitFor { -not (Test-Path $old.Exe) } 'the uninstall of the old one'
if (Offered) { throw 'The Open With entry was left behind' }
if (Test-Path $found) { throw 'The installed file was left behind' }
QueueKept
Write-Host 'Installers, updates and the update in place: all good.'
