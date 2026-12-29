[CmdletBinding()]
param([ValidateSet('Install','Remove','Check')][string]$Action='Check',[switch]$Elevated)
$ErrorActionPreference='Stop'
$root=Join-Path $env:ProgramFiles 'HandDatum'
$guid='{976AD53E-D3DF-4B38-A1F9-2403C5C2D29D}'
$libGuid='{B34A7F0A-7374-43C1-B490-BEC01E1E1DD9}'
$reg=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe'
$bin=Join-Path $PSScriptRoot 'bin'
$files=@('HandDatum.dll','SolidWorks.Interop.sldworks.dll','SolidWorks.Interop.swpublished.dll','使用说明.txt')
$entry="Registry::HKEY_LOCAL_MACHINE\SOFTWARE\SOLIDWORKS\Addins\$guid"
$cls="Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CLSID\$guid\InprocServer32"
$tlb="Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Classes\TypeLib\$libGuid\1.0\0\win64"
$hostExe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
function Test-HandDatumRegistration {
    $status=[ordered]@{}
    $status.Addin=Test-Path -LiteralPath $entry
    $status.CLSID=Test-Path -LiteralPath $cls
    $status.TypeLib64=Test-Path -LiteralPath $tlb
    $status.Installed=Test-Path -LiteralPath "$root\HandDatum.dll"
    $status.Startup=Test-Path -LiteralPath "HKCU:\Software\SOLIDWORKS\AddInsStartup\$guid"
    $status.Log="$env:LOCALAPPDATA\HandDatum\addin.log"
    [pscustomobject]$status
}
if($Action -eq 'Check'){Test-HandDatumRegistration;return}
$admin=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if(!$admin){
    if($Elevated){throw '需要管理员权限注册 SOLIDWORKS 加载项。'}
    $arg='-NoLogo -NoProfile -ExecutionPolicy Bypass -File "'+$PSCommandPath+'" -Action '+$Action+' -Elevated'
    $child=Start-Process -FilePath $hostExe -ArgumentList $arg -Verb RunAs -WindowStyle Hidden -Wait -PassThru
    if($child.ExitCode -ne 0){throw '注册操作未完成。请检查管理员权限及 SOLIDWORKS 是否正在占用文件，详见 C:\ProgramData\HandDatum\setup.log。'}
    Test-HandDatumRegistration
    if($Action -eq 'Install'){Write-Host '已安装。重启 SOLIDWORKS 后，在「工具 → 加载项」勾选 URDF 基准助手。'}else{Write-Host '已卸载。'}
    return
}
$logDir=Join-Path $env:ProgramData 'HandDatum'
New-Item -ItemType Directory -Force -Path $logDir|Out-Null
Start-Transcript -Path "$logDir\setup.log" -Append |Out-Null
try{
    if(![Environment]::Is64BitProcess){throw '需要使用 64 位 Windows PowerShell。'}
    if(Test-Path -LiteralPath $root){
        if(((Get-Item -LiteralPath $root).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw '安装目录不能为链接。'}
    }
    if($Action -eq 'Install'){
        foreach($f in $files){if(!(Test-Path -LiteralPath (Join-Path $bin $f) -PathType Leaf)){throw "缺少文件 $f"}}
        New-Item -ItemType Directory -Force -Path $root |Out-Null
        foreach($f in $files){Copy-Item -LiteralPath (Join-Path $bin $f) -Destination (Join-Path $root $f) -Force}
        & $reg "$root\HandDatum.dll" /nologo /codebase "/tlb:$root\HandDatum.tlb"
        if($LASTEXITCODE -ne 0){throw 'RegAsm 注册失败。'}
        $r=Test-HandDatumRegistration
        if(!$r.Addin -or !$r.CLSID -or !$r.TypeLib64){throw 'COM 或加载项注册不完整，请查看安装记录。'}
    }else{
        if(!(Test-Path -LiteralPath "$root\HandDatum.dll")){throw '没有找到可卸载的 HandDatum 安装。'}
        & $reg "$root\HandDatum.dll" /nologo /unregister "/tlb:$root\HandDatum.tlb"
        if($LASTEXITCODE -ne 0){throw 'RegAsm 无法注销该加载项。'}
        foreach($f in ($files+@('HandDatum.tlb'))){
            $target=Join-Path $root $f
            if(Test-Path -LiteralPath $target -PathType Leaf){Remove-Item -LiteralPath $target -Force}
        }
    }
    Test-HandDatumRegistration
}finally{Stop-Transcript|Out-Null}
