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

if (Test-Path -LiteralPath $destination) {
    & git -C $project apply --check --reverse '--directory=Packages/com.unity.entities' $patch
    if ($LASTEXITCODE -eq 0) {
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
& git -C $project apply "--directory=$stageRelative" $patch
if ($LASTEXITCODE -ne 0) {
    throw "Patch application failed. The staged package is available at $stage."
}

Move-Item -LiteralPath $stage -Destination $destination
Write-Output "Applied CP-LS-01 to $destination"
