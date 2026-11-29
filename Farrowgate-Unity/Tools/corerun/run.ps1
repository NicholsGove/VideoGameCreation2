# Compiles the game's core with Unity's bundled C# compiler and runs its checks
# on Unity's bundled .NET runtime, without starting the editor.
#   run.ps1                  every unit test and the smoke play-through
#   run.ps1 -Only "world:"   only the tests whose names start with that
#   run.ps1 -Shots <folder>  pictures of the world beyond the farm (see Shots.cs)
param([string]$Only = "", [string]$Shots = "")
$p = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$data = 'C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Data'
$dotnet = "$data\NetCoreRuntime\dotnet.exe"
$csc = "$data\DotNetSdkRoslyn\csc.dll"
$fw = Get-ChildItem "$data\NetCoreRuntime\shared\Microsoft.NETCore.App" | Select-Object -First 1
$out = "$p\Library\CoreRun"
New-Item -ItemType Directory -Force $out | Out-Null
# only the managed assemblies: the runtime folder also holds native ones the compiler cannot read
$refs = Get-ChildItem "$($fw.FullName)\*.dll" | Where-Object { ($_.Name -like 'System*' -or $_.Name -eq 'netstandard.dll' -or $_.Name -like 'Microsoft.Win32*' -or $_.Name -eq 'Microsoft.CSharp.dll') -and $_.Name -notlike '*Native*' } | ForEach-Object { "-r:`"$($_.FullName)`"" }
$src = @(Get-ChildItem "$p\Assets\Farrowgate\Core" -Recurse -Filter *.cs) + @(Get-ChildItem "$PSScriptRoot\*.cs") | ForEach-Object { "`"$($_.FullName)`"" }
$rsp = "$out\build.rsp"
(@('-nologo', '-nostdlib', '-langversion:9.0', '-nullable:disable', '-optimize+', '-nowarn:CS0649,CS0169,CS0414,CS0162,CS0219,CS8632', "-out:`"$out\CoreRun.dll`"") + $refs + $src) | Set-Content $rsp -Encoding utf8
& $dotnet $csc "@$rsp"
if ($LASTEXITCODE -ne 0) { Write-Output "BUILD FAILED"; exit 2 }
@"
{ "runtimeOptions": { "tfm": "net6.0", "framework": { "name": "Microsoft.NETCore.App", "version": "$($fw.Name)" } } }
"@ | Set-Content "$out\CoreRun.runtimeconfig.json" -Encoding ascii
Push-Location $p
if ($Shots -ne "") {
    # frames as data, then painted into PNGs beside them
    & $dotnet "$out\CoreRun.dll" "Assets\StreamingAssets\fg" shots $Shots
    $code = $LASTEXITCODE
    python "$PSScriptRoot\paint.py" "Assets\StreamingAssets\fg" $Shots
} else {
    & $dotnet "$out\CoreRun.dll" "Assets\StreamingAssets\fg" $Only
    $code = $LASTEXITCODE
}
Pop-Location
exit $code
