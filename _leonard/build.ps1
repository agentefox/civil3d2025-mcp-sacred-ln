# Compila servidor y plugin, instala el bundle y firma el DLL - Ing. Leonard Natividad
$ErrorActionPreference = 'Stop'
Start-Transcript -Path 'D:\MCP\build-log.txt' -Force | Out-Null
$L = Split-Path -Parent $MyInvocation.MyCommand.Path
$Repo = Split-Path -Parent $L
function Run($exe, [string[]]$a) { & $exe @a; if ($LASTEXITCODE -ne 0) { throw "$exe fallo (codigo $LASTEXITCODE)" } }
if (Get-Process acad -ErrorAction SilentlyContinue) { Write-Host '   Civil 3D abierto: el plugin nuevo se cargara al reiniciarlo.' -ForegroundColor Yellow }
Push-Location $Repo
try {
  Write-Host '-- Servidor Node' -ForegroundColor Yellow
  Run npm.cmd @('install','--no-audit','--no-fund')
  Run npm.cmd @('run','build')
  if (-not (Test-Path "$Repo\build\index.js")) { throw 'No se genero build\index.js' }

  Write-Host '-- Plugin C# (Release)' -ForegroundColor Yellow
  $proj = Get-ChildItem "$Repo\Civil3D-MCP-Plugin" -Filter *.csproj | Select-Object -First 1
  $refs = "/p:Civil3DReferencesPath=$Repo\C_References"
  $logDir = 'D:\MCP'
  # Civil 3D 2025 (esta instalacion) exige System.Runtime 10.0 -> net10.0-windows
  $tf = 'net10.0-windows'
  $csproj = Get-Content $proj.FullName -Raw
  if ($csproj -notmatch "<TargetFramework>$tf</TargetFramework>") {
    $csproj = $csproj -replace '<TargetFramework>[^<]+</TargetFramework>', "<TargetFramework>$tf</TargetFramework>"
    Set-Content $proj.FullName $csproj -Encoding UTF8
    Remove-Item (Join-Path $proj.DirectoryName 'obj') -Recurse -Force -ErrorAction SilentlyContinue
  }
  & dotnet build $proj.FullName -c Release $refs -nologo "-flp1:logfile=$logDir\dotnet-errores.log;errorsonly" "-flp2:logfile=$logDir\dotnet-avisos.log;warningsonly"
  if ($LASTEXITCODE -ne 0) { throw "La compilacion del plugin fallo. Errores en $logDir\dotnet-errores.log" }
  $out = Join-Path $proj.DirectoryName "bin\Release\$tf"
  $dll = Get-ChildItem $out -Filter '*.dll' | Where-Object { $_.BaseName -match 'Civil3D.*Mcp|Mcp.*Plugin' } | Select-Object -First 1
  if (-not $dll) { throw "No se encontro el DLL del plugin en $out" }
  Write-Host "   DLL: $($dll.Name) ($tf)"

  Write-Host '-- Bundle de carga automatica' -ForegroundColor Yellow
  $B = "$env:APPDATA\Autodesk\ApplicationPlugins\Civil3dMcpSacred.bundle"
  New-Item -ItemType Directory -Force "$B\Contents" | Out-Null
  $stamp = Get-Date -Format 'yyyyMMddHHmmss'
  $newName = "$($dll.BaseName)_$stamp.dll"
  Copy-Item $dll.FullName (Join-Path "$B\Contents" $newName) -Force
  $pdb = Join-Path $out "$($dll.BaseName).pdb"
  if (Test-Path $pdb) { Copy-Item $pdb (Join-Path "$B\Contents" "$($dll.BaseName)_$stamp.pdb") -Force }
  # limpiar versiones anteriores (si alguna esta bloqueada se deja para la proxima)
  Get-ChildItem "$B\Contents" -Filter "$($dll.BaseName)*" | Where-Object { $_.BaseName -ne "$($dll.BaseName)_$stamp" } | ForEach-Object { Remove-Item $_.FullName -Force -ErrorAction SilentlyContinue }
  Get-ChildItem "$B\Contents" -Filter "Civil3DMcpPlugin_*" | ForEach-Object { Remove-Item $_.FullName -Force -ErrorAction SilentlyContinue }
  Write-Host "   Bundle actualizado: $newName"
  $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<ApplicationPackage SchemaVersion="1.0" AutodeskProduct="AutoCAD" ProductType="Application" Name="Civil3D MCP Sacred-LN" Description="MCP para Civil 3D 2025. Version mejorada y firmada por Ing. Leonard Natividad. Base: Sacred-G/Civil3D-mcp (MIT)." AppVersion="1.3.0" Author="Ing. Leonard Natividad" ProductCode="{6B1E2C4A-5D7F-4A31-9C8E-2F0A1B3C5D7E}" UpgradeCode="{0E4B7A2C-91D3-4F58-B6A0-3C2D1E5F7A9B}">
  <CompanyDetails Name="Ing. Leonard Natividad" />
  <Components>
    <RuntimeRequirements OS="Win64" Platform="AutoCAD*" SeriesMin="R25.0" SeriesMax="R25.0" />
    <ComponentEntry AppName="Civil3dMcpSacred" ModuleName="./Contents/$newName" LoadOnAutoCADStartup="True" />
  </Components>
</ApplicationPackage>
"@
  Set-Content -Path "$B\PackageContents.xml" -Value $xml -Encoding UTF8

  Write-Host '-- Firma Ing. Leonard Natividad' -ForegroundColor Yellow
  & "$L\firmar.ps1" -Dll "$B\Contents\$newName"
  Write-Host 'Compilacion e instalacion correctas.' -ForegroundColor Green
}
catch { Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red; throw }
finally { Pop-Location; Stop-Transcript | Out-Null }
