# Check the local M6 build before a capture. No files are modified or launched.
[CmdletBinding()]
param([string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath "$PSScriptRoot\..").FullName
$outDir = if ($PackageDirectory) { (Get-Item -LiteralPath $PackageDirectory).FullName }
          else { Join-Path (Split-Path $root -Parent) 'release-M6' }
if ((Get-Content -LiteralPath "$root\Art\Songling\Yun.json" -Raw) -match '"Town[0-9]+"\s*:') {
    throw 'Retired town sprite in the field atlas.'
}
foreach ($path in 'Game\Landscape.cs','Art\Songling\YunPaths.png','Art\Songling\YunPaving.png','Art\Songling\YunRoad.png') {
    if (Test-Path -LiteralPath "$root\$path") { throw "Retired map file: $path" }
}
$assembly = Get-Item -LiteralPath "$outDir\data_WenXian_windows_x86_64\WenXian.dll"
$built = Get-Item -LiteralPath "$root\.godot\mono\temp\bin\ExportRelease\win-x64\WenXian.dll"
$pck = Get-Item -LiteralPath "$outDir\WenXian.pck"
$dllHash = (Get-FileHash -LiteralPath $assembly.FullName).Hash
if ($dllHash -ne (Get-FileHash -LiteralPath $built.FullName).Hash) {
    throw 'The package DLL differs from the local ExportRelease build. Rebuild from the current project.'
}
$sources = Get-ChildItem -LiteralPath "$root\Game","$root\UI","$root\Sim","$root\Art" -Recurse -File -Filter '*.cs'
foreach ($file in @($sources) + (Get-Item -LiteralPath "$root\WenXian.csproj")) {
    if ($file.LastWriteTimeUtc -gt $built.LastWriteTimeUtc) { throw "Rebuild after editing $($file.FullName)" }
}
foreach ($file in Get-Item -LiteralPath "$root\Tests\Package.gd","$root\project.godot","$root\Art\GreatWildLand\land.png") {
    if ($file.LastWriteTimeUtc -gt $pck.LastWriteTimeUtc) { throw "Repack after editing $($file.FullName)" }
}

# Godot 4 PCK index. The packer creates project.godot, the class cache and
# the trimmed land texture. Other entries are direct copies of project files.
$reader = [IO.BinaryReader]::new($pck.OpenRead())
$entries = @{}
try {
    if ($reader.ReadUInt32() -ne 0x43504447 -or $reader.ReadUInt32() -ne 4) { throw 'Unexpected PCK format' }
    $reader.BaseStream.Position = 32
    $index = $reader.ReadInt64()
    if ($index -lt 40 -or $index -ge $pck.Length) { throw 'Incomplete PCK' }
    $reader.BaseStream.Position = $index
    $count = $reader.ReadUInt32()
    for ($i = 0; $i -lt $count; $i++) {
        $length = $reader.ReadInt32()
        if ($length -lt 1 -or $length -gt 8192) { throw 'Invalid PCK entry' }
        $name = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($length)).TrimEnd([char]0)
        $reader.BaseStream.Position += 16
        $entries[$name] = [BitConverter]::ToString($reader.ReadBytes(16)).Replace('-','')
        $reader.BaseStream.Position += 4
    }
} finally { $reader.Dispose() }
foreach ($name in 'Data/Arsenal.wxa','Data/Arsenal40.png','Data/Arsenal80.png','Data/Arsenal160.png','Data/RelicIcons.png','Data/SilkIcons.webp',
                   'Data/SocialMotion.wxa','Art/Songling/FoundingTent.png','Art/Songling/FoundingMat.png',
                   'Data/ManualModels.wxa','Data/WolfKing.wxa','Data/RelicModels.wxa','Data/GroundModels.wxa','Data/FlightModels.wxa',
                   'Art/Folio/Attire.png','Art/Folio/Goods.png','Art/Folio/Frontispiece.png','Art/Folio/CloudRiver.png',
                   'Art/Songling/AlpineValley.png','Art/Songling/YunSilt.png','Art/Songling/CompassRose.png','Art/Songling/Shuttlecock.png','Art/Songling/TalkMark.png',
                   'Art/Songling/ProduceGrass.png','Art/Songling/ProduceTracks.png','Art/Songling/ProduceWild.png') {
    if (!$entries.ContainsKey($name)) { throw "Missing current asset: $name" }
}
$rigScenes = foreach ($species in 'boar','pangolin','serpent','dhole','mill','toad','stump','mantis','watchman','shanxiao','gatherer','lotus','kite') {
    $rig = "Art/GreatWildBeasts/Rigged/$species"
    if (!$entries.ContainsKey("$rig.scn") -or !$entries.ContainsKey("$rig.glb")) { throw "Missing current rig: $rig" }
    "$rig.scn"
}
foreach ($name in $entries.Keys) {
    if ($name -match '^Art/Songling/Yun(Paths|Road|Paving)\.png$' -or $name -match '^Art/Songling/(songling\.|sect_2x\.|skiff\d|jian_|zhou_|lan_)' -or
        $name -match '^Data/(BattleMotion|DeckMotion|DeckStand|FieldMotion|FlightMotion|MapMotion|MapWardrobe|RescueMotion|WeaponMotion)\.wxa$') {
        throw "Retired asset in package: $name"
    }
    if ($name -in 'project.godot','.godot/global_script_class_cache.cfg','Art/GreatWildLand/land.png' -or $name -in $rigScenes) { continue }
    $path = [IO.Path]::GetFullPath((Join-Path $root $name))
    if (!$path.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid resource path' }
    if ((Get-FileHash -LiteralPath $path -Algorithm MD5).Hash -ne $entries[$name]) { throw "Resource mismatch: $name" }
}
if ((Get-Item -LiteralPath $pck.FullName).LastWriteTimeUtc -ne $pck.LastWriteTimeUtc -or
    (Get-FileHash -LiteralPath $assembly.FullName).Hash -ne $dllHash) { throw 'Build changed during verification' }
"M6 $count entries checked. DLL SHA256 $dllHash"
