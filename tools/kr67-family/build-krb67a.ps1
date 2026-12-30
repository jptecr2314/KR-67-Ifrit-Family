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
$plugin = Join-Path $Output 'BepInEx/plugins/Krb67a'
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
$references = @('mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule',
    'UnityEngine.PhysicsModule','UnityEngine.ParticleSystemModule','UnityEngine.AudioModule','UnityEngine.ImageConversionModule','UnityEngine.UI','UnityEngine.UIModule','Mirage') | ForEach-Object { "/reference:$managed/$_.dll" }
$references += @("/reference:$core/BepInEx.dll", "/reference:$core/0Harmony.dll")
$references += @("/reference:$managed/Unity.Addressables.dll", "/reference:$managed/Unity.ResourceManager.dll")
$sources = @('IfritSource.cs','IfritRecipe.cs','IfritChart.cs','IfritTexture.cs','Kr67Loadouts.cs','Krb67aPlugin.cs','Kr67X2.cs','Kr67X2Sweep.cs','Kr67X2Diagram.cs','Kr67Shutdown.cs','Kr67Ekt.cs','Kr67WingDamage.cs','Krb67aVisual.cs','Krb67aPaint.cs','Krb67aLiveries.cs','Krb67aStores.cs','Krb67aStructure.cs','Krb67aPylonFit.cs','Krb67aWingActuator.cs',
    'X2Fracture.cs','Krb67aDamageDisplay.cs','Krb67aTipEffects.cs','Kr67BVisual.cs','TandemR4.cs','Kr67TandemTrim.cs','Kr67BStores.cs') | ForEach-Object { "$repo/src/Kr67Family/$_" }
. "$PSScriptRoot/multicrew/embedded-inputs.ps1"
$crewInputs = Get-Kr67CrewBuildInputs $repo $managed
. "$PSScriptRoot/ifrit-resources.ps1"
$work = New-Item -ItemType Directory -Path (Join-Path $Output ("maps-" + [guid]::NewGuid().ToString('N')))
try {
    $inputs = @(Get-IfritInputs $AssetRoot 'Krb67a' $work.FullName)
    if ($inputs.Count -ne 28) { throw 'Incomplete Ifrit inputs' }
    & $Compiler /noconfig /nologo /target:library /langversion:latest /nostdlib+ /deterministic+ @references @inputs "/out:$plugin/Krb67a.dll" @sources @crewInputs
    if ($LASTEXITCODE -ne 0) { throw 'KRB-67A plugin compilation failed.' }
} finally {
    Get-ChildItem -LiteralPath $work.FullName -Filter '*.deflate' -File | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    Remove-Item -LiteralPath $work.FullName
}
Get-FileHash -LiteralPath "$plugin/Krb67a.dll"

