param(
    [string]$AssetRoot = $env:KR67_ASSET_ROOT,
    [Parameter(Mandatory)][string]$Runtime,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Compiler
)
$ErrorActionPreference = 'Stop'
$Runtime = (Resolve-Path -LiteralPath $Runtime).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$managed = Join-Path $Runtime 'NuclearOption_Data/Managed'
$core = Join-Path $Runtime 'BepInEx/core'
$plugin = Join-Path $Output 'BepInEx/plugins/Kr67B'
$references = @('mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.ImageConversionModule',
    'UnityEngine.PhysicsModule','UnityEngine.UI','UnityEngine.UIModule','Mirage') | ForEach-Object { "/reference:$managed/$_.dll" }
$references += @("/reference:$core/BepInEx.dll", "/reference:$core/0Harmony.dll")
$sources = @('IfritSource.cs','IfritRecipe.cs','Kr67Loadouts.cs','Kr67BPlugin.cs','Kr67BVisual.cs','TandemR4.cs','Kr67TandemTrim.cs','Kr67BStores.cs','Kr67BPylonIndicator.cs') | ForEach-Object { "$repo/src/Kr67Family/$_" }
. "$PSScriptRoot/multicrew/embedded-inputs.ps1"
$crewInputs = Get-Kr67CrewBuildInputs $repo $managed
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
. "$PSScriptRoot/ifrit-resources.ps1"
$inputs = @(Get-IfritInputs $AssetRoot 'Kr67B')
if ($inputs.Count -ne 2) { throw 'Incomplete Ifrit inputs' }
& $Compiler /noconfig /nologo /target:library /langversion:latest /nostdlib+ /deterministic+ @references @inputs "/resource:$repo/tandem-r4.bin,Ifrit/Kr67B/tandem-r4.bin" "/out:$plugin/Kr67B.dll" @sources @crewInputs
if ($LASTEXITCODE -ne 0) { throw 'KR-67B plugin compilation failed.' }
Get-FileHash -LiteralPath "$plugin/Kr67B.dll"

