param(
    [string]$BepInExCore,
    [string]$AssetRoot = $env:KR67_ASSET_ROOT,
    [Parameter(Mandatory)][string]$Runtime,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Compiler
)
$ErrorActionPreference = 'Stop'
$Runtime = (Resolve-Path -LiteralPath $Runtime).Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$managed = Join-Path $Runtime 'NuclearOption_Data/Managed'
$core = if ($BepInExCore) { (Resolve-Path -LiteralPath $BepInExCore).Path } else { Join-Path $Runtime 'BepInEx/core' }
$plugin = Join-Path $Output 'BepInEx/plugins/Kr67Ngad'
$references = @('mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.AudioModule','UnityEngine.TextRenderingModule','UnityEngine.InputLegacyModule','UnityEngine.PhysicsModule','UnityEngine.ImageConversionModule','UnityEngine.UI','UnityEngine.UIModule','Mirage','Mirage.SocketLayer','UnityEngine.AssetBundleModule','UnityEngine.ParticleSystemModule','Unity.Mathematics','Unity.Burst') |
    ForEach-Object { "/reference:$managed/$_.dll" }
$references += @("/reference:$core/BepInEx.dll", "/reference:$core/0Harmony.dll")
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
$sources = @('IfritSource.cs','IfritRecipe.cs','Kr67Loadouts.cs','Kr67Vapor.cs','Kr67VaporVolume.cs','Kr67NgadPlugin.cs','Kr67Refueling.cs','Kr67ProbeBay.cs','NgadFlightModel.cs','NgadFlightControls.cs','IfritVariants.cs','IfritEnergy.cs','IfritStock.cs','Kr67VariantMenu.cs','NgadMiddleStations.cs','NgadPylonIndicator.cs') |
    ForEach-Object { "$repo/src/Kr67Family/$_" }
$sources += @("$repo/src/Fs20VariantOverlayLayout.cs", "$repo/src/Fs20FlightEnvelope.cs", "$repo/src/Fs20TVaporEnvelope.cs")
$ExperimentZ = $true
if ($ExperimentZ) {
    $sources += @('/define:KR67Z_LAB', "$repo/src/Kr67Family/Kr67Z.cs", "$repo/src/Kr67Family/Kr67ZProfile.cs")
}
. "$PSScriptRoot/ifrit-resources.ps1"
$inputs = @(Get-IfritInputs $AssetRoot 'Kr67Ngad')
if ($inputs.Count -ne 2) { throw 'Incomplete Ifrit inputs' }
& $Compiler /nologo /target:library /langversion:latest /nostdlib+ /deterministic+ @references @inputs "/resource:$repo/assets/fs20-vapor/Fs20Vapor.bundle,Fs20Vapor.bundle" "/out:$plugin/Kr67Ngad.dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'KR-67 NGAD build failed.' }
Get-FileHash -LiteralPath "$plugin/Kr67Ngad.dll"
