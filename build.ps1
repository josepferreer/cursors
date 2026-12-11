# Compila Cursors.exe con el compilador de C# que trae Windows (.NET Framework 4).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll'
New-Item -ItemType Directory -Force dist | Out-Null

# 1) Primera pasada sin icono, para que el propio programa dibuje cursores.ico.
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /out:dist\Cursors.exe $refs Cursors.cs
if ($LASTEXITCODE) { exit 1 }
$muestra = Join-Path $PSScriptRoot 'muestra'
Start-Process dist\Cursors.exe -ArgumentList '/export', "`"$muestra`"" -Wait

# 2) Compilación final con el icono.
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:muestra\cursores.ico /out:dist\Cursors.exe $refs Cursors.cs
if ($LASTEXITCODE) { exit 1 }
Write-Host 'Listo: dist\Cursors.exe'
