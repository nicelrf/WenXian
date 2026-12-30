param(
    [Parameter(Mandatory=$true)][string]$Godot,
    [string]$Template=(Join-Path $env:APPDATA 'Godot/export_templates/4.8.stable.mono/windows_release_x86_64.exe')
)
$ErrorActionPreference='Stop'
$project=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$outDir=Join-Path (Split-Path $project -Parent) 'release-M6'
$engine=(Resolve-Path -LiteralPath $Godot).Path
$baseExe=(Resolve-Path -LiteralPath $Template).Path
$nugets=Join-Path (Split-Path $engine -Parent) 'GodotSharp/Tools/nupkgs'
if(!(Test-Path -LiteralPath $nugets)){throw 'Pass the Godot 4.8 .NET console executable next to GodotSharp.'}
$cache=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget/packages'}
$null=New-Item -Path $outDir -ItemType Directory -Force
Push-Location $project
try {
    # Use the matching Godot SDK distributed with the editor.
    $xml=[Security.SecurityElement]::Escape($nugets)
    $sources=Join-Path $env:TEMP ("wx-nuget-"+[guid]::NewGuid().ToString()+".config")
    [IO.File]::WriteAllText($sources,"<configuration><packageSources><clear/><add key='engine' value='$xml'/><add key='nuget' value='https://api.nuget.org/v3/index.json'/></packageSources></configuration>")
    & dotnet publish WenXian.csproj -c ExportRelease -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -p:GodotTargetPlatform=windows --configfile $sources -o (Join-Path $outDir 'data_WenXian_windows_x86_64')
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    Copy-Item -LiteralPath $baseExe -Destination (Join-Path $outDir 'WenXian.exe') -Force
    $lines=& $engine --headless --path . --script Tests/Package.gd --quit-after 2 -- $outDir
    $lines | Write-Output
    if($LASTEXITCODE -ne 0 -or -not ($lines -match 'PCK ok')){throw 'Godot failed to build resources.'}
    $runtime=Get-Content -LiteralPath (Join-Path $outDir 'data_WenXian_windows_x86_64/WenXian.runtimeconfig.json') -Raw | ConvertFrom-Json
    $version=$runtime.runtimeOptions.includedFrameworks[0].version
    foreach($name in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT'){
        Copy-Item -LiteralPath (Join-Path $cache "microsoft.netcore.app.runtime.win-x64/$version/$name") -Destination (Join-Path $outDir "DOTNET-$name") -Force
    }
    Write-Output $outDir
} finally {
    if ($sources -and (Test-Path -LiteralPath $sources)) {Remove-Item -LiteralPath $sources -Force}
    Pop-Location
}
