
param([string]$ProjectRoot=$PSScriptRoot, [switch]$Test, [switch]$LauncherOnly)
$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs=@('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.Web.Extensions.dll')
# Compile locally before copying into the shared Mac/Windows project folder.
$stage=Join-Path $env:TEMP ('IFCBatch-build-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$stage\IFC Export.exe" $refs "$ProjectRoot\Launcher.cs" "$ProjectRoot\AppTheme.cs" "$ProjectRoot\NativeChrome.cs" "$ProjectRoot\ThemeScrollPanel.cs" "$ProjectRoot\RevitProgress.cs" "$ProjectRoot\DragGrid.cs" "$ProjectRoot\BatchRuntime.cs" "$ProjectRoot\WindowControls.cs" "$ProjectRoot\Journal.cs" "$ProjectRoot\LogViewer.cs" "$ProjectRoot\LayoutDiagnostic.cs" "$ProjectRoot\AppVersion.cs" "$ProjectRoot\RevitDiscovery.cs" "/win32manifest:$ProjectRoot\app.manifest" "/win32icon:$ProjectRoot\Assets\AppIcon.ico"
if($LASTEXITCODE -ne 0){throw 'Ошибка сборки приложения'}
Copy-Item -LiteralPath "$ProjectRoot\IFC Export.exe.config" -Destination "$stage\IFC Export.exe.config" -Force
$null=[Reflection.AssemblyName]::GetAssemblyName("$stage\IFC Export.exe")
Copy-Item -LiteralPath "$stage\IFC Export.exe" -Destination "$ProjectRoot\IFC Export.exe" -Force
if(!$LauncherOnly) {
 & "$ProjectRoot\Build-Workers.ps1" -ProjectRoot $ProjectRoot -Test:$Test
}
Write-Host 'Сборка завершена. Запустите IFC Export.exe'
if($Test) {
 & $csc /nologo /target:exe /platform:anycpu "/out:$stage\QueueChecks.exe" $refs "/r:$stage\IFC Export.exe" "$ProjectRoot\QueueChecks.cs" "$ProjectRoot\FeatureChecks.cs" "$ProjectRoot\StatusProgressBridge.cs"
 if($LASTEXITCODE -ne 0){throw 'Ошибка сборки проверок'}
 Copy-Item -LiteralPath "$stage\QueueChecks.exe" -Destination "$ProjectRoot\QueueChecks.exe" -Force
 & "$stage\QueueChecks.exe"
 if($LASTEXITCODE -ne 0){throw 'Проверки очереди не прошли'}
 $diagnostics=Join-Path $stage 'layout-dpi'
 $diagnosticArgs=@('--layout-check',('"{0}"' -f $diagnostics))
 $window=Start-Process -FilePath "$stage\IFC Export.exe" -ArgumentList $diagnosticArgs -WindowStyle Hidden -PassThru
 if(!$window.WaitForExit(20000)){throw ('Диагностика DPI не завершилась; PID='+$window.Id)}
 if($window.ExitCode -ne 0){throw ('Проверка DPI не прошла: '+$diagnostics+'\layout.txt')}
 Get-Content -LiteralPath (Join-Path $diagnostics 'layout.txt') | Select-String 'DPI=|CHECK:' | ForEach-Object {Write-Host $_.Line}
 $close=Join-Path $stage 'close-check'
 $window=Start-Process -FilePath "$stage\IFC Export.exe" -ArgumentList '--close-check',('"{0}"' -f $close) -WindowStyle Hidden -PassThru
 if(!$window.WaitForExit(5000)){throw 'Процесс IFC Export не завершился после закрытия окна.'}
 if($window.ExitCode -ne 0){throw 'Проверка закрытия приложения не прошла.'}
 Get-Content -LiteralPath (Join-Path $close 'result.txt') | Write-Host
}









