param(
 [string]$ProjectRoot=$PSScriptRoot,
 [ValidateRange(2020,2026)][int[]]$Years=(2020..2026),
 [string]$RevitRoot=(Join-Path $env:ProgramFiles 'Autodesk'),
 [string]$DotnetRoot=(Join-Path $env:ProgramFiles 'dotnet'),
 [switch]$Test
)
$ErrorActionPreference='Stop'
$stage=Join-Path $env:TEMP ('IFCBatch-workers-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$frameworkCsc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$frameworkRefs=@('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll','/r:System.Web.Extensions.dll')
foreach($year in $Years){
 $revit=Join-Path $RevitRoot "Revit $year"
 foreach($api in @('RevitAPI.dll','RevitAPIUI.dll')){
  if(!(Test-Path -LiteralPath (Join-Path $revit $api))){throw "Не найден API Revit ${year}: $revit\$api. Для частичной сборки укажите -Years; полный установщик требует все семь модулей."}
 }
 $work=Join-Path $stage $year
 New-Item -ItemType Directory -Path $work | Out-Null
 $target=if($year -ge 2025){'.NETCoreApp,Version=v8.0'}else{'.NETFramework,Version=v4.8'}
 $attributes=Join-Path $work 'WorkerVersion.cs'
 @"
using System.Reflection;
using System.Runtime.Versioning;
[assembly:TargetFramework("$target")]
[assembly:AssemblyMetadata("RevitVersion","$year")]
"@ | Set-Content -LiteralPath $attributes -Encoding UTF8
 $arguments=@('/nologo','/target:library','/platform:x64','/optimize+',"/out:$work\IFCBatch.Worker.dll","/r:$revit\RevitAPI.dll","/r:$revit\RevitAPIUI.dll","$ProjectRoot\Worker.cs","$ProjectRoot\PresetLoader.cs","$ProjectRoot\RevitProgress.cs","$ProjectRoot\StatusProgressBridge.cs","$ProjectRoot\Journal.cs","$ProjectRoot\AppVersion.cs",$attributes)
 if($year -ge 2025){
  $roslyn=Get-ChildItem -Path "$DotnetRoot\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1
  if(!$roslyn){throw 'Для сборки Revit 2025–2026 требуется .NET SDK 8 или новее.'}
  # Prefer reference assemblies; fall back to installed .NET 8 shared assemblies for offline builds.
  $core=Get-ChildItem -Path "$DotnetRoot\packs\Microsoft.NETCore.App.Ref\8.*\ref" -Directory -Filter net8.0 -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
  $desktop=Get-ChildItem -Path "$DotnetRoot\packs\Microsoft.WindowsDesktop.App.Ref\8.*\ref" -Directory -Filter net8.0 -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
  if(!$core -or !$desktop){
   $core=Get-ChildItem -Path "$DotnetRoot\shared\Microsoft.NETCore.App\8.*" | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
   $desktop=Get-ChildItem -Path "$DotnetRoot\shared\Microsoft.WindowsDesktop.App\8.*" | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
  }
  if(!$core -or !$desktop){throw 'Требуются reference packs .NET 8 и WindowsDesktop 8 либо установленный .NET Desktop Runtime 8 x64.'}
  $managed=@{}
  foreach($folder in @($core.FullName,$desktop.FullName)){
   foreach($file in Get-ChildItem -LiteralPath $folder -Filter '*.dll'){
    try{$null=[Reflection.AssemblyName]::GetAssemblyName($file.FullName);$managed[$file.Name]=$file.FullName}catch [BadImageFormatException]{}
   }
  }
  $response=Join-Path $work 'compile.rsp'
  @('/nostdlib+','/define:NET8')+@($managed.Values | ForEach-Object {'/r:"'+$_+'"'})+@($arguments | ForEach-Object {'"'+$_+'"'}) | Set-Content -LiteralPath $response -Encoding UTF8
  & "$DotnetRoot\dotnet.exe" $roslyn.FullName "@$response"
 }else{
  & $frameworkCsc $frameworkRefs $arguments
 }
 if($LASTEXITCODE -ne 0){throw "Ошибка сборки модуля Revit $year"}
 $dest=Join-Path $ProjectRoot "bin\$year"
 New-Item -ItemType Directory -Force -Path $dest | Out-Null
 try{Copy-Item -LiteralPath "$work\IFCBatch.Worker.dll" -Destination "$dest\IFCBatch.Worker.dll" -Force}
 catch [System.IO.IOException]{throw "Модуль Revit $year занят. Закройте использующий его Revit и повторите сборку."}
 Write-Host "Revit $year — $target — OK"
}
if($Test){
 if(!$managed){throw 'Проверки всех семи модулей требуют сборку с -Years 2020,2021,2022,2023,2024,2025,2026.'}
 $check=Join-Path $stage 'WorkerCompatibilityChecks.dll'
 $response=Join-Path $stage 'checks.rsp'
 @('/nologo','/target:exe','/nostdlib+')+@($managed.Values | ForEach-Object {'/r:"'+$_+'"'})+@('"/out:'+ $check+'"','"'+$ProjectRoot+'\WorkerCompatibilityChecks.cs"') | Set-Content -LiteralPath $response -Encoding UTF8
 & "$DotnetRoot\dotnet.exe" $roslyn.FullName "@$response"
 if($LASTEXITCODE -ne 0){throw 'Ошибка сборки проверок совместимости'}
 '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"8.0.0"}}}' | Set-Content -LiteralPath (Join-Path $stage 'WorkerCompatibilityChecks.runtimeconfig.json') -Encoding ASCII
 & "$DotnetRoot\dotnet.exe" $check $ProjectRoot $RevitRoot (Join-Path $stage 'journal-checks')
 if($LASTEXITCODE -ne 0){throw 'Проверки совместимости Revit не прошли'}
}
