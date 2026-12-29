param([string]$Api="D:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist")
$ErrorActionPreference="Stop"
if(!(Test-Path -LiteralPath "$Api\SolidWorks.Interop.sldworks.dll")){$Api="$env:ProgramFiles\SOLIDWORKS Corp\SOLIDWORKS\api\redist"}
$compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$bin=Join-Path $PSScriptRoot 'bin'
$src=Join-Path $PSScriptRoot 'src'
New-Item -ItemType Directory -Force -Path $bin|Out-Null
foreach($a in @('sldworks','swpublished')){
    Copy-Item -LiteralPath "$Api\SolidWorks.Interop.$a.dll" -Destination $bin -Force
}
if(Test-Path -LiteralPath "$PSScriptRoot\使用说明.txt"){ Copy-Item -LiteralPath "$PSScriptRoot\使用说明.txt" -Destination $bin -Force }
$keyDir=Join-Path $env:LOCALAPPDATA 'HandDatum\Build'
New-Item -ItemType Directory -Path $keyDir -Force |Out-Null
$key=Join-Path $keyDir 'Assembly.snk'
if(!(Test-Path -LiteralPath $key)){
    $csp=[System.Security.Cryptography.CspParameters]::new()
    $csp.KeyNumber=2
    $rsa=[System.Security.Cryptography.RSACryptoServiceProvider]::new(2048,$csp)
    try{$rsa.PersistKeyInCsp=$false; [IO.File]::WriteAllBytes($key,$rsa.ExportCspBlob($true))}finally{$rsa.Dispose()}
}
$refs=@('/nologo','/optimize+','/platform:x64','/codepage:65001',"/r:$bin\SolidWorks.Interop.sldworks.dll","/r:$bin\SolidWorks.Interop.swpublished.dll",'/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.Linq.dll')
$files=Get-ChildItem -LiteralPath $src -Filter '*.cs' | Where-Object Name -ne 'Launcher.cs'|Select-Object -ExpandProperty FullName
& $compiler @refs /target:library "/keyfile:$key" "/out:$bin\HandDatum.dll" @files
if($LASTEXITCODE -ne 0){throw 'Addin compile failed'}
& $compiler @refs /target:winexe "/r:$bin\HandDatum.dll" "/out:$bin\URDF基准助手.exe" "$src\Launcher.cs"
if($LASTEXITCODE -ne 0){throw 'Window compile failed'}
Write-Output 'HandDatum x64 build OK'
