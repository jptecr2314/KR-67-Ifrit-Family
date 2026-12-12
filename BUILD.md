# Compilar os plugins da v0.1

Use PowerShell 7 no Windows, Nuclear Option 0.34.6 com BepInEx 5 e o csc.exe do Microsoft.Net.Compilers.Toolset 4.8.0 (net472). Aponte $game para a raiz do jogo, $csc para o executável do compilador, $out para uma pasta vazia fora do jogo e $fs para VortexConventional.dll da família FS-20 se quiser o U. Execute na raiz dos fontes.

~~~powershell
foreach ($part in 'kr67b','krb67a','ngad') {
    & "./tools/kr67-family/build-$part.ps1" -Runtime $game -Compiler $csc -Output $out
}
# Complemento opcional
& ./tools/kr67-family/build-kr67u.ps1 -Runtime $game -Compiler $csc -Output $out -FamilyDll $fs
~~~

Os scripts geram as DLLs. Use os recursos da mesma versão do ZIP principal. Extraia o ZIP em uma área de trabalho e sobreponha apenas as DLLs correspondentes de BepInEx/plugins. As malhas, pinturas e cenas do Blender não são recriadas por esta compilação. O compilador, as bibliotecas do jogo, o BepInEx e os plugins externos são fornecidos separadamente.
