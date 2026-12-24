# Stage a fresh local SteamPipe tree. This script never runs SteamCMD.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$BuildDirectory)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $BuildDirectory).Path
if ((Split-Path $root -Leaf) -notmatch '^Windows-Demo-\d{8}-\d{6}$') {
    throw 'Pass one timestamped Windows-Demo build directory.'
}
$source = Join-Path $root 'player'
$content = Join-Path $root 'content'
$scripts = Join-Path $root 'scripts'
$output = Join-Path $root 'output'
foreach ($folder in $content,$scripts,$output) {
    if (Test-Path -LiteralPath $folder) { throw "Use a fresh build. Already exists: $folder" }
}
$scenes = Get-Content -LiteralPath (Join-Path $root 'requested-scenes.txt')
if ($scenes[0] -ne 'Assets/CrowdPunch/Scenes/Bootstrap.unity' -or $scenes.Count -lt 2) {
    throw 'Missing Bootstrap or playable scenes.'
}
$unexpected = Get-Content -LiteralPath (Join-Path $root 'packed-scenes.txt') | Where-Object {
    $_ -match '/Campaign/Campaign_\d+\.unity$' -and $_ -notin $scenes
}
if ($unexpected) { throw "Unexpected packaged encounters: $unexpected" }

$data = 'CrowdPunchDemo_Data'
$required = @('CrowdPunchDemo.exe','UnityPlayer.dll','DirectML.dll','dstorage.dll','dstoragecore.dll',"$data/globalgamemanagers",
    "$data/StreamingAssets/aa/catalog.bin","$data/StreamingAssets/aa/settings.json",
    "$data/Managed/Assembly-CSharp.dll","$data/Managed/com.rlabrecque.steamworks.net.dll",
    "$data/Managed/Unity.Localization.dll","$data/Managed/Unity.Entities.dll",
    "$data/Plugins/x86_64/steam_api64.dll","$data/Plugins/x86_64/lib_burst_generated.dll",'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll')
foreach ($item in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $source $item) -PathType Leaf)) { throw "Missing $item" }
}
$catalog = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Join-Path $source "$data/StreamingAssets/aa/catalog.bin")))
$tables = [regex]::Matches($catalog,'CrowdPunch UI_[A-Za-z0-9-]+') | ForEach-Object Value | Sort-Object -Unique
if ($tables.Count -ne 31) { throw "Expected 31 UI languages, found $($tables.Count)." }

# Check the actual Unity scene table in the uncompressed Windows Mono player.
$manager = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Join-Path $source "$data/globalgamemanagers")))
$actual = [regex]::Matches($manager,'Assets/CrowdPunch/Scenes/[a-zA-Z0-9_/ ]+\.unity') | ForEach-Object Value
if (($actual -join '|') -cne ($scenes -join '|')) { throw "Packaged scene order differs: $actual" }
$levels = @(Get-ChildItem -LiteralPath (Join-Path $source $data) -File | Where-Object Name -Match '^level\d+$')
if ($levels.Count -ne $scenes.Count) { throw 'Incorrect level count in player.' }

$entityFolder = Join-Path $source "$data/StreamingAssets/EntityScenes"
$sections = @(Get-ChildItem -LiteralPath $entityFolder -File -Filter '*.entities')
$headers = @(Get-ChildItem -LiteralPath $entityFolder -File -Filter '*.entityheader')
if ($headers.Count -lt ($scenes.Count - 1) -or $sections.Count -lt $headers.Count) {
    throw 'Missing baked ECS scenes or sections.'
}
foreach ($header in $headers) {
    if (!($sections.Name -like "$($header.BaseName).*")) { throw "No section for $($header.Name)." }
}
$exclude = 'Plugins[\\/]ARM64[\\/]|DoNotShip|BackUpThisFolder|BurstDebugInformation|DevelopmentPlayer|(^|[\\/])(steam_appid\.txt|Steamworks\.NET\.txt|\.env|credentials[^\\/]*)$|\.(pdb|mdb|dbg|sym|map|log|bak|dmp|cs|ps1|py|vdf|cmd|bat|sh|aspx|pem|key|pfx|user|sln|csproj)$'
$files = foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse -Force) {
    $relative = $file.FullName.Substring($source.Length+1)
    if ($relative -notmatch $exclude -and $relative -match '^(CrowdPunchDemo\.exe$|UnityPlayer\.dll$|DirectML\.dll$|dstorage(core)?\.dll$|UnityCrashHandler64\.exe$|D3D12\\|MonoBleedingEdge\\|CrowdPunchDemo_Data\\)') {
        $relative
    }
}
foreach ($folder in $content,$scripts,$output) { [void][IO.Directory]::CreateDirectory($folder) }
foreach ($relative in $files) {
    $target = Join-Path $content $relative
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::Copy((Join-Path $source $relative),$target)
}
$staged = @(Get-ChildItem -LiteralPath $content -Recurse -File -Force)
if ($staged.Count -ne $files.Count -or ($staged.FullName -match $exclude)) { throw 'Check content file list.' }
$files | Sort-Object | Set-Content -LiteralPath (Join-Path $root 'upload-files.txt') -Encoding UTF8
$vdf = Join-Path $scripts 'app_build_5964740.vdf'
@'
"AppBuild"
{
    "AppID" "5964740"
    "Desc" "Crowd Punch Demo - Windows x64"
    "ContentRoot" "..\content\"
    "BuildOutput" "..\output\"
    "Depots"
    {
        "5964741"
        {
            "FileMapping"
            {
                "LocalPath" "*"
                "DepotPath" "."
                "Recursive" "1"
            }
        }
    }
}
'@ | Set-Content -LiteralPath $vdf -Encoding ASCII
[pscustomobject]@{
    Content = $content
    VDF = $vdf
    FileCount = $staged.Count
    Bytes = ($staged | Measure-Object Length -Sum).Sum
}
