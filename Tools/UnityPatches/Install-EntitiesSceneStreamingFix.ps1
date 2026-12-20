param(
    [Parameter(Mandatory = $true)]
    [string] $UnityEditorPath
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$editor = Split-Path -Parent (Resolve-Path -LiteralPath $UnityEditorPath).Path
$source = Join-Path $editor 'Data/Resources/PackageManager/BuiltInPackages/com.unity.entities'
$loader = 'Unity.Scenes/AsyncLoadSceneOperation.cs'
$patch = Join-Path $PSScriptRoot 'entities-6.6.0-cp-ls-01.patch'
$destination = Join-Path $project 'Packages/com.unity.entities'
$expectedSourceHash = '76775F4FB588235500709BAF4F24CC3CBBED7635724FA77807204A508872AE4D'
$expectedPatchedHash = '54752443548DBB8136AC69B07C9961CE2FBCC152E0C7E4A298440445C3247BB2'

function Test-PatchedLoader([string] $packagePath) {
    $loaderPath = Join-Path $packagePath $loader
    if (-not (Test-Path -LiteralPath $loaderPath -PathType Leaf)) {
        return $false
    }

    $text = [IO.File]::ReadAllText($loaderPath).Replace("`r`n", "`n")
    $bytes = [Text.Encoding]::UTF8.GetBytes($text)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $hash = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '')
        return $hash -eq $expectedPatchedHash
    }
    finally {
        $sha.Dispose()
    }
}

if (Test-Path -LiteralPath $destination) {
    if (Test-PatchedLoader $destination) {
        Write-Output "CP-LS-01 patch is already applied in $destination"
        return
    }

    throw "An existing Entities override is present at $destination. Inspect it before replacing it."
}

$sourceManifest = Get-Content -Raw -LiteralPath (Join-Path $source 'package.json') | ConvertFrom-Json
if ($sourceManifest.name -ne 'com.unity.entities' -or
    $sourceManifest.version -ne '6.6.0' -or
    (Get-FileHash -LiteralPath (Join-Path $source $loader)).Hash -ne $expectedSourceHash) {
    throw 'The installed Entities source differs from the version reviewed for CP-LS-01.'
}

# Keep the package outside the Unity package resolver until the patch has applied.
$stageRelative = 'Temp/EntitiesStreamingFix-' + [Guid]::NewGuid().ToString('N')
$stage = Join-Path $project $stageRelative
New-Item -ItemType Directory -Path (Split-Path -Parent $stage) -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $stage -Recurse
# Git can check out the patch with CRLF while Unity ships the loader with LF.
& git -C $project apply --ignore-space-change "--directory=$stageRelative" $patch
if ($LASTEXITCODE -ne 0 -or -not (Test-PatchedLoader $stage)) {
    throw "Could not produce the approved CP-LS-01 loader. The staged package is available at $stage."
}

Move-Item -LiteralPath $stage -Destination $destination
Write-Output "Applied CP-LS-01 to $destination"
