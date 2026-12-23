# Makes the Windows installers and update files with vpk, two packages from the one publish
# folder. The installer test and the release both pack through here, so what is proved is what
# is released.
#
#  New: ReconTowers.RTMediaPlayer, RTMediaPlayer.exe, channel "rtwin" (releases.rtwin.json).
#       This is the Setup and the portable zip people download.
#  Old: ReconTowers.ReconMediaPlayer, ReconMediaPlayer.exe, the default channel
#       (releases.win.json). The alphas installed under the old name read exactly that, so they
#       update in place and keep their folder. Update-only: its Setup and portable zip are
#       removed, so nobody picks them. (The installer test keeps them, with -KeepLegacySetup.)
param(
  [Parameter(Mandatory)] [string] $Publish,   # the folder "dotnet publish" made
  [Parameter(Mandatory)] [string] $Version,
  [Parameter(Mandatory)] [string] $Output,
  [string] $ReleaseNotes,
  [switch] $KeepLegacySetup
)
$ErrorActionPreference = 'Stop'

$notes = @()
if ($ReleaseNotes) { $notes = '--releaseNotes', $ReleaseNotes }

# Setup refuses a Windows older than this (10, version 22H2) with its own plain message.
$script:runtime = 'win10.0.19045-x64'

function Pack([string] $id, [string] $dir, [string] $exe, [string[]] $more) {
  vpk pack --packId $id --packVersion $Version --packDir $dir `
    --mainExe $exe --packTitle 'RT Media Player' --runtime $script:runtime --packAuthors 'Recon Towers' `
    --icon build/icon.ico --outputDir $Output @more @notes
  if ($LASTEXITCODE -ne 0) { throw "Packing $id $Version failed" }
}

Pack 'ReconTowers.RTMediaPlayer' $Publish 'RTMediaPlayer.exe' @('--channel', 'rtwin')
# Named as people expect. Nothing reads these names: the updater reads releases.rtwin.json.
foreach ($kind in 'Setup.exe', 'Portable.zip') {
  Move-Item (Join-Path $Output "ReconTowers.RTMediaPlayer-rtwin-$kind") (Join-Path $Output "ReconTowers.RTMediaPlayer-win-$kind") -Force
}

# The same files with the program under its old name, so an old install is updated in place.
# The program finds its own library by the name written inside it, so the rename is safe.
$legacy = Join-Path ([IO.Path]::GetTempPath()) "rmp-legacy-$([guid]::NewGuid().ToString('N'))"
Copy-Item $Publish $legacy -Recurse
try {
  Move-Item (Join-Path $legacy 'RTMediaPlayer.exe') (Join-Path $legacy 'ReconMediaPlayer.exe')
  Pack 'ReconTowers.ReconMediaPlayer' $legacy 'ReconMediaPlayer.exe' @()
} finally {
  Remove-Item $legacy -Recurse -Force
}
if (-not $KeepLegacySetup) {
  Remove-Item (Join-Path $Output 'ReconTowers.ReconMediaPlayer-win-Setup.exe'), (Join-Path $Output 'ReconTowers.ReconMediaPlayer-win-Portable.zip')
}
