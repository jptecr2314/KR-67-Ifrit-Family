param(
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
$plugin = Join-Path $Output 'BepInEx/plugins/Kr67U'
$references = @('mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','Mirage','UnityEngine.AudioModule','UnityEngine.UI','UnityEngine.UIModule','UniTask','UnityEngine.InputLegacyModule','Rewired_Core','UnityEngine.TextRenderingModule','UnityEngine.PhysicsModule') |
    ForEach-Object { "/reference:$managed/$_.dll" }
$references += @("/reference:$core/BepInEx.dll", "/reference:$core/0Harmony.dll")
New-Item -ItemType Directory -Force -Path $plugin | Out-Null
$sources = @('Kr67UPlugin.cs','Kr67UCamera.cs','Kr67UFlightControl.cs','Kr67UJamming.cs','Kr67UAirframe.cs') |
    ForEach-Object { "$repo/src/Kr67Family/$_" }
& $Compiler /noconfig /nologo /target:library /langversion:latest /nostdlib+ /deterministic+ @references "/out:$plugin/Kr67U.dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'KR-67U plugin compilation failed.' }
Get-FileHash -LiteralPath "$plugin/Kr67U.dll"


