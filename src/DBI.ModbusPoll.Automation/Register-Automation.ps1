param([switch]$Unregister)
$ErrorActionPreference = 'Stop'
if (![Environment]::Is64BitProcess) { throw 'Use 64-bit PowerShell for this x64 build.' }
$server = (Resolve-Path (Join-Path $PSScriptRoot 'DBI.ModbusPoll.Automation.comhost.dll')).Path
$library = (Resolve-Path (Join-Path $PSScriptRoot 'Automation.tlb')).Path
$libId = '{66EE86CF-A40B-417B-8012-D96B2B6C0A03}'
$ids = @{Application='{02CB75BA-DF13-4849-A199-7AE82AA78047}'; Document='{DA49B5CB-6C72-4829-BBBF-21C542883950}'}
$classes = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Classes', $true)
$entries = [ordered]@{}
$entries["TypeLib\$libId\1.0\0\win64"] = $library
foreach ($kind in $ids.Keys) {
    $id = $ids[$kind]
    $name = "DBIModbusPoll.$kind"
    $entries["CLSID\$id\InprocServer32"] = $server
    $entries["CLSID\$id\ProgID"] = $name
    $entries["$name\CLSID"] = $id
}
try {
    foreach ($path in $entries.Keys) {
        $key = $classes.OpenSubKey($path)
        if (!$key) { continue }
        try {
            if ($key.GetValue('') -ne $entries[$path]) { throw "Another registration owns $path." }
        } finally { $key.Close() }
    }
    foreach ($path in $entries.Keys) {
        if ($Unregister) { $classes.DeleteSubKey($path, $false); continue }
        $key = $classes.CreateSubKey($path)
        try {
            $key.SetValue('', $entries[$path])
            if ($path.EndsWith('InprocServer32')) { $key.SetValue('ThreadingModel', 'Both') }
        } finally { $key.Close() }
    }
    if ($Unregister) {
        foreach ($path in @("TypeLib\$libId\1.0\0", "TypeLib\$libId\1.0", "TypeLib\$libId") + @($ids.Values | ForEach-Object { "CLSID\$_" }) + @($ids.Keys | ForEach-Object { "DBIModbusPoll.$_" })) {
            $key = $classes.OpenSubKey($path)
            if (!$key) { continue }
            try { $empty = $key.SubKeyCount -eq 0 -and $key.ValueCount -eq 0 } finally { $key.Close() }
            if ($empty) { $classes.DeleteSubKey($path, $false) }
        }
    }
} finally { $classes.Close() }
