# Building the 0.1.18.1 plugins

Use PowerShell 7 on Windows, Nuclear Option 0.35 with BepInEx 5, and csc.exe from Microsoft.Net.Compilers.Toolset 4.8.0 (net472). Set $game to the game directory, $csc to the compiler executable and $out to an empty folder outside the game. For the authored resource inputs, extract the [v0.1.12 family ZIP](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.12/KR-67-Ifrit-Family.zip) to an empty staging directory. Its SHA-256 is 4fb1beb0f1151765fffea96cd988d32fa846f97f4b149d73ebd70e12e8f92976. Set $assets to that extracted BepInEx/plugins directory. The scripts verify 32 non-code inputs against tools/kr67-family/ifrit-resources.sha256. They never read the older binaries. Run the following from the source root.

~~~powershell
$env:KR67_ASSET_ROOT = $assets
foreach ($part in 'kr67b','krb67a','ngad','kr67u') {
    & "./tools/kr67-family/build-$part.ps1" -Runtime $game -Compiler $csc -Output $out
}
~~~

These scripts build the four DLLs. Distribute the four DLLs under BepInEx/plugins. The build embeds the assets into the assemblies and compresses the BC7 maps individually. The build does not regenerate meshes, liveries or Blender scenes. Supply the compiler, game assemblies, BepInEx and external plugins separately.

Keep `assets/fs20-vapor/Fs20Vapor.bundle` in the exported tree. The NGAD build embeds this shader in the family assembly that supplies the aircraft selector. No separate FS-20 installation is required.

The NGAD build also compiles the KR-67Z. All peers need the same four plugins so they register the same aircraft in the same order.

Keep tandem-r4.bin in the source root and maralto.bin in tools/kr67-family. The former contains cockpit adjustments and trim. The latter updates the Mar Alto paint using the verified original input.
