# Builds X14FanControl.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK needed.  -AsInvoker builds a variant without the admin requirement (for demo/testing).
# -Dev (implied by -AsInvoker) adds the test switches --demo, --snapshot, --gaming, --forest, --bench, --noanim.
# Release builds (no switch) contain none of them.
param(
    [string]$Out = (Join-Path $PSScriptRoot 'X14FanControl.exe'),
    [switch]$AsInvoker,
    [switch]$Dev
)
$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "C#-Compiler nicht gefunden: $csc" }

$src = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
# pictures of the forest layout, embedded as resources "skin.<file>"
$resources = Get-ChildItem (Join-Path $PSScriptRoot 'src\skin') -File | ForEach-Object { "/resource:$($_.FullName),skin.$($_.Name)" }
if ($AsInvoker) {
    $tmp = Join-Path ([IO.Path]::GetTempPath()) 'X14FanControl.asinvoker.manifest'
    (Get-Content $manifest -Raw) -replace 'requireAdministrator', 'asInvoker' | Set-Content $tmp -Encoding utf8
    $manifest = $tmp
}

$defines = @()
if ($Dev -or $AsInvoker) { $defines += '/define:DEVTOOLS' }

& $csc /nologo /target:winexe /optimize+ /codepage:65001 /warn:4 "/out:$Out" "/win32manifest:$manifest" "/win32icon:$(Join-Path $PSScriptRoot 'src\app.ico')" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll @defines `
    @resources $src
if ($LASTEXITCODE -ne 0) { throw "Build fehlgeschlagen (Exit $LASTEXITCODE)" }
Write-Host "OK: $Out"
