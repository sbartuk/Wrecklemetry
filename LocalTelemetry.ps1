param([Parameter(Mandatory=$true)][ValidateSet('Enable','Restore')] [string] $Mode)
$ErrorActionPreference = 'Stop'
$root = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Wreckfest 2'
$configs = @(Get-ChildItem -LiteralPath $root -Directory | ForEach-Object {
    $p = Join-Path $_.FullName 'savegame\telemetry\config.json'
    if (Test-Path -LiteralPath $p -PathType Leaf) { $p }
})
if ($configs.Count -ne 1) { throw 'Expected a single WF2 player telemetry config. No changes made.' }
$config = $configs[0]
$backup = Join-Path $PSScriptRoot 'telemetry-before.json'
$off = 'BC68D65B006EB1770752E4FAE78036C7CE26BAEF3197AE9FA2DF413B999A30A0'
$on  = 'FB24479A3CFE8D8A6685D70096DE90EEF1C51AC5CF41B2F65896E09C279678A0'
$current = (Get-FileHash -LiteralPath $config).Hash
if ($current -notin @($on,$off)) { throw 'Your telemetry settings have changed. Leaving them untouched.' }
if ($Mode -eq 'Enable') {
    if ($current -eq $on) { Write-Output 'Local telemetry already enabled.'; return }
    if (!(Test-Path -LiteralPath $backup)) { [IO.File]::Copy($config,$backup,$false) }
    $source = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($config))
    $data = [Text.Encoding]::UTF8.GetBytes(($source -creplace '"enabled": 0,(\s*)"ip":','"enabled": 1,$1"ip":'))
    $expected = $on
} else {
    if ($current -eq $off) { Write-Output 'Original settings already in place.'; return }
    $data = [IO.File]::ReadAllBytes($backup)
    $expected = $off
}
if ((Get-FileHash -LiteralPath $backup).Hash -ne $off) { throw 'Original backup did not verify.' }
$tmp = $config + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
try {
    [IO.File]::WriteAllBytes($tmp,$data)
    if ((Get-FileHash -LiteralPath $tmp).Hash -ne $expected) { throw 'Unexpected output. No settings changed.' }
    if ((Get-FileHash -LiteralPath $config).Hash -ne $current) { throw 'Settings changed while preparing the update.' }
    [IO.File]::Replace($tmp,$config,[NullString]::Value)
    if ((Get-FileHash -LiteralPath $config).Hash -ne $expected) { throw 'Unable to verify telemetry settings.' }
} finally {
    if (Test-Path -LiteralPath $tmp -PathType Leaf) { [IO.File]::Delete($tmp) }
}
$settings = Get-Content -Raw -LiteralPath $config | ConvertFrom-Json
Write-Output "Verified local UDP enabled=$($settings.udp[0].enabled) to $($settings.udp[0].ip) port $($settings.udp[0].port). Server enabled=$($settings.server[0].enabled)."
