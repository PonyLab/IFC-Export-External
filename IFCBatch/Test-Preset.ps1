param([Parameter(Mandatory=$true)][string]$PresetPath,[string]$ProjectRoot)
$ErrorActionPreference='Stop'
if(!$ProjectRoot){$ProjectRoot=Split-Path -Parent $MyInvocation.MyCommand.Path}
$stage=Join-Path $env:TEMP ('IFCBatch-preset-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$sources=@("$ProjectRoot\PresetLoader.cs","$ProjectRoot\PresetChecks.cs")
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe "/out:$stage\PresetChecks.exe" /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll $sources
if($LASTEXITCODE -ne 0){throw 'Legacy preset test compilation failed'}
Write-Host 'Testing JavaScriptSerializer contract (Revit 2021-2024)'
& "$stage\PresetChecks.exe" $PresetPath
if($LASTEXITCODE -ne 0){throw 'Legacy preset test failed'}
$dotnet=Join-Path $env:ProgramFiles 'dotnet'
$roslyn=Get-ChildItem "$dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1
$core=Get-ChildItem "$dotnet\shared\Microsoft.NETCore.App\8.*" | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
if(!$roslyn -or !$core){throw '.NET SDK and .NET 8 runtime required'}
$newtonsoft=Join-Path $env:ProgramFiles 'Autodesk\Revit 2025\Newtonsoft.Json.dll'
Copy-Item -LiteralPath $newtonsoft -Destination (Join-Path $stage 'Newtonsoft.Json.dll')
$managed=@()
foreach($file in Get-ChildItem -LiteralPath $core.FullName -Filter '*.dll'){
 try{$null=[Reflection.AssemblyName]::GetAssemblyName($file.FullName);$managed+=('/r:"'+$file.FullName+'"')}catch [BadImageFormatException]{}
}
$response=Join-Path $stage 'checks.rsp'
@('/nologo','/target:exe','/nostdlib+','/define:NET8',('/r:"'+$newtonsoft+'"'),('/out:"'+$stage+'\PresetChecks.dll"'))+$managed+@($sources | ForEach-Object {'"'+$_+'"'}) | Set-Content -LiteralPath $response -Encoding UTF8
& "$dotnet\dotnet.exe" $roslyn.FullName "@$response"
if($LASTEXITCODE -ne 0){throw '.NET 8 preset test compilation failed'}
'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' | Set-Content -LiteralPath (Join-Path $stage 'PresetChecks.runtimeconfig.json') -Encoding ASCII
Write-Host 'Testing Newtonsoft.Json converter contract (Revit 2025-2026)'
& "$dotnet\dotnet.exe" "$stage\PresetChecks.dll" $PresetPath
if($LASTEXITCODE -ne 0){throw '.NET 8 preset test failed'}
Write-Host 'PASS: sample JSON importer checks. Native Revit configuration and model export require an in-Revit test.'
