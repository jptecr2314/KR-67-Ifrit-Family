# Building the v0.1.10 plugins

Use PowerShell 7 on Windows, Nuclear Option 0.35 with BepInEx 5, and csc.exe from Microsoft.Net.Compilers.Toolset 4.8.0 (net472). Set $game to the game directory, $csc to the compiler executable and $out to an empty folder outside the game. Run the following from the source root.

~~~powershell
foreach ($part in 'kr67b','krb67a','ngad','kr67u') {
    & "./tools/kr67-family/build-$part.ps1" -Runtime $game -Compiler $csc -Output $out
}
~~~

These scripts build the four DLLs. Extract the matching main ZIP into a staging directory and replace only the corresponding DLLs under BepInEx/plugins. The build does not regenerate meshes, liveries or Blender scenes. Supply the compiler, game assemblies, BepInEx and external plugins separately.

Keep `assets/fs20-vapor/Fs20Vapor.bundle` in the exported tree. The NGAD build embeds this shader in the family assembly that supplies the aircraft selector. No separate FS-20 installation is required.

The NGAD build also compiles the KR-67Z. Keep the X2 and EKT folders under `Krb67a` and the matching tandem meshes under both `Krb67a` and `Kr67B`. All peers need the same four plugins and assets so they register the same aircraft in the same order.
