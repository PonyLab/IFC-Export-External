param([string]$AppRoot=(Split-Path $PSScriptRoot -Parent),[string]$OutputRoot)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$version=(Get-Item -LiteralPath (Join-Path $AppRoot 'IFC Export.exe')).VersionInfo.ProductVersion
if($version -ne '1.0.17'){throw 'Этот установщик предназначен для стабильной 1.0.17.'}
if(!$OutputRoot){$OutputRoot=Join-Path (Split-Path $AppRoot -Parent) ('IFCBatch_Distribution\'+$version)}
New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null
$stage=Join-Path $env:TEMP ('IFCBatch-distribution-'+[Guid]::NewGuid().ToString('N'))
$payload=Join-Path $stage 'payload'
New-Item -ItemType Directory -Path $payload | Out-Null
$files=@('IFC Export.exe','IFC Export.exe.config')+@(2020..2026 | ForEach-Object {"bin\$_\IFCBatch.Worker.dll"})
foreach($relative in $files){if(!(Test-Path -LiteralPath (Join-Path $AppRoot $relative))){throw "Неполный комплект Revit 2020–2026: отсутствует $relative. Сначала выполните Build.ps1 без -LauncherOnly."}}
foreach($relative in $files){
 $target=Join-Path $payload $relative
 New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
 Copy-Item -LiteralPath (Join-Path $AppRoot $relative) -Destination $target
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PORTABLE_README.txt') -Destination (Join-Path $payload 'README.txt')
$xml=New-Object Xml.XmlDocument
$package=$xml.CreateElement('Package');$package.SetAttribute('id','IFCExport');$package.SetAttribute('version',$version);$null=$xml.AppendChild($package)
Get-ChildItem -LiteralPath $payload -File -Recurse | ForEach-Object {
 $entry=$xml.CreateElement('File')
 $entry.SetAttribute('path',$_.FullName.Substring($payload.Length+1))
 $entry.SetAttribute('bytes',$_.Length.ToString([Globalization.CultureInfo]::InvariantCulture))
 $entry.SetAttribute('sha256',(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)
 $null=$package.AppendChild($entry)
}
$xml.Save((Join-Path $payload 'package.xml'))
$archive=Join-Path $stage 'payload.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
$manifest=Join-Path $stage 'setup.manifest'
$manifestText=Get-Content -Raw -LiteralPath (Join-Path $AppRoot 'app.manifest')
$manifestText=$manifestText.Replace('IFCBatch.Launcher','IFCBatch.Setup')
$manifestText=$manifestText.Replace('</assembly>','<application xmlns="urn:schemas-microsoft-com:asm.v3"><windowsSettings><dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness></windowsSettings></application></assembly>')
$manifestText | Set-Content -LiteralPath $manifest -Encoding UTF8
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setup=Join-Path $stage 'IFC Export Setup.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$setup" "/win32manifest:$manifest" "/win32icon:$AppRoot\Assets\AppIcon.ico" "/resource:$archive,payload.zip" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll (Join-Path $PSScriptRoot 'Installer.cs') (Join-Path $PSScriptRoot 'Upgrade.cs') (Join-Path $PSScriptRoot 'UpgradeChecks.cs') (Join-Path $AppRoot 'RevitDiscovery.cs')
if($LASTEXITCODE -ne 0){throw 'Ошибка сборки установщика'}
$test=Join-Path $stage 'installer-test'
$p=Start-Process -FilePath $setup -ArgumentList '--self-test',('"{0}"' -f $test) -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(30000)){throw ('Проверка установщика не завершилась, PID='+$p.Id)}
if($p.ExitCode -ne 0){throw ('Проверка установщика не прошла: '+$test+'\failure.txt')}
Get-Content -LiteralPath (Join-Path $test 'result.txt') -Encoding UTF8 | Write-Output
$portable=Join-Path $OutputRoot 'IFC Export'
if(Test-Path -LiteralPath $portable){throw 'Папка готового portable уже существует. Для пересборки укажите другой OutputRoot.'}
Copy-Item -LiteralPath $payload -Destination $portable -Recurse
Copy-Item -LiteralPath $archive -Destination (Join-Path $OutputRoot 'IFC Export Portable.zip') -Force
Copy-Item -LiteralPath $setup -Destination (Join-Path $OutputRoot ([IO.Path]::GetFileName($setup))) -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PORTABLE_README.txt') -Destination (Join-Path $OutputRoot 'README.txt') -Force
Copy-Item -LiteralPath (Join-Path $test 'result.txt') -Destination (Join-Path $OutputRoot 'VERIFICATION.txt') -Force
Get-ChildItem -LiteralPath $OutputRoot -File | Where-Object {$_.Extension -in @('.zip','.exe')} | ForEach-Object {(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash+'  '+$_.Name} | Set-Content -LiteralPath (Join-Path $OutputRoot 'SHA256SUMS.txt') -Encoding UTF8
Write-Output ('Комплект готов: '+$OutputRoot)







