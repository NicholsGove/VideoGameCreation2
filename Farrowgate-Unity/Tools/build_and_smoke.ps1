# Builds the Windows player with Unity in batch mode, then runs the built game's own checks.
# Results: Logs\build.log, Logs\smoke.log and a one-line summary in Logs\last_build.txt
$p = Split-Path -Parent $PSScriptRoot
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe'
$sum = "$p\Logs\last_build.txt"
Remove-Item "$p\Logs\build.log", "$p\Logs\smoke.log", $sum -ErrorAction SilentlyContinue
$u = Start-Process $unity -ArgumentList '-batchmode','-quit','-projectPath',$p,'-logFile',"$p\Logs\build.log",'-executeMethod','Farrowgate.EditorTools.Batch.BuildWindows' -PassThru; $u.WaitForExit()
$b = (Select-String -Path "$p\Logs\build.log" -Pattern 'Farrowgate build:|error CS' | Select-Object -Last 4 | ForEach-Object { $_.Line }) -join "`n"
$x = Start-Process "$p\Builds\Windows\Farrowgate.exe" -ArgumentList '-batchmode','-nographics','--smoke','--log',"$p\Logs\smoke.log" -PassThru; $x.WaitForExit()
$s = (Select-String -Path "$p\Logs\smoke.log" -Pattern '== |FAIL|Exception' | Select-Object -Last 5 | ForEach-Object { $_.Line }) -join "`n"
Set-Content $sum ("$(Get-Date -Format s)`n$b`n$s")
