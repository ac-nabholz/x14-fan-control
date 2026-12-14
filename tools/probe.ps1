# X14 Fan Control - read-only diagnostics
#
# Reads the Acer WMI interface (AcerGamingFunction) and the thermal sensors of this laptop.
# Calls ONLY Get* methods and changes nothing. Run as administrator:
#   Right-click PowerShell > "Run as administrator", then:
#   powershell -ExecutionPolicy Bypass -File .\probe.ps1
# Output: probe-result.txt next to this script. Attach it to a GitHub issue to help support
# more models. It contains no serial numbers or personal data, only model name and sensor values.

$out = Join-Path $PSScriptRoot 'probe-result.txt'
$log = New-Object System.Collections.Generic.List[string]
function Add-Line($s) { $log.Add($s); Write-Host $s }

$cs = Get-CimInstance Win32_ComputerSystem
$bios = Get-CimInstance Win32_BIOS
Add-Line ("Model: {0} {1}" -f $cs.Manufacturer, $cs.Model)
Add-Line ("BIOS:  {0}" -f $bios.SMBIOSBIOSVersion)
Add-Line ("CPU:   {0}" -f (Get-CimInstance Win32_Processor | Select-Object -First 1).Name)
Add-Line ("GPU:   {0}" -f ((Get-CimInstance Win32_VideoController | ForEach-Object Name) -join ', '))

try {
    $o = Get-CimInstance -Namespace root\WMI -ClassName AcerGamingFunction -ErrorAction Stop
} catch {
    Add-Line "ERROR: $($_.Exception.Message)  (started as administrator?)"
    $log | Set-Content -Path $out -Encoding utf8
    Read-Host 'Press Enter to exit'
    exit 1
}
Add-Line ("AcerGamingFunction instances: " + @($o).Count)

function Invoke-Get($method, [uint32]$in) {
    try {
        $r = Invoke-CimMethod -InputObject $o -MethodName $method -Arguments @{ gmInput = $in } -ErrorAction Stop
        return ('0x{0:X16}' -f [uint64]$r.gmOutput)
    } catch { return "ERR $($_.Exception.Message)" }
}

Add-Line ''
Add-Line '--- GetGamingSysInfo (sensors: input = 0x01 | id<<8) ---'
foreach ($id in 0..20) {
    $in = [uint32](0x01 -bor ($id -shl 8))
    Add-Line ('Sensor {0,2} (0x{0:X2})  in=0x{1:X4}  -> {2}' -f $id, $in, (Invoke-Get 'GetGamingSysInfo' $in))
}
Add-Line ''
Add-Line '--- GetGamingFanBehavior ---'
foreach ($in in 0x1, 0x8, 0x9) {
    Add-Line ('in=0x{0:X2}  -> {1}' -f $in, (Invoke-Get 'GetGamingFanBehavior' ([uint32]$in)))
}
Add-Line ''
Add-Line '--- GetGamingFanSpeed (1 = CPU fan, 4 = GPU fan) ---'
foreach ($in in 0x1, 0x4) {
    Add-Line ('in=0x{0:X2}  -> {1}' -f $in, (Invoke-Get 'GetGamingFanSpeed' ([uint32]$in)))
}
Add-Line ''
Add-Line '--- GetGamingProfile / ProfileSetting / MiscSetting ---'
foreach ($m in 'GetGamingProfile', 'GetGamingProfileSetting', 'GetGamingMiscSetting') {
    foreach ($in in 0x0, 0x1, 0x2, 0x0B) {
        Add-Line ('{0} in=0x{1:X2}  -> {2}' -f $m, $in, (Invoke-Get $m ([uint32]$in)))
    }
}

Add-Line ''
Add-Line '--- ACPI thermal zones ---'
try {
    Get-CimInstance -Namespace root\WMI -ClassName MSAcpi_ThermalZoneTemperature -ErrorAction Stop | ForEach-Object {
        Add-Line ('{0}: {1:N1} C' -f $_.InstanceName, (($_.CurrentTemperature / 10) - 273.15))
    }
} catch { Add-Line "Thermal zones ERR $($_.Exception.Message)" }

$log | Set-Content -Path $out -Encoding utf8
Write-Host ''
Write-Host "Saved to $out"
Read-Host 'Press Enter to exit'
