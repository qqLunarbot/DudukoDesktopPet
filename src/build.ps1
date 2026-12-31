param([string]$OutFile = "Yuetuan.exe",[switch]$TestBuild)
$ErrorActionPreference="Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
    $compiler=Join-Path $fx 'csc.exe'
    if(!(Test-Path -LiteralPath $compiler)){throw "Install .NET Framework 4.8 (64-bit Windows)."}
    $refs=@("System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll","System.Xml.dll","System.Xaml.dll","WPF\WindowsBase.dll","WPF\PresentationCore.dll","WPF\PresentationFramework.dll")
    $params=@('/nologo','/codepage:65001','/platform:anycpu','/optimize+','/debug-','/target:winexe','/win32manifest:app.manifest','/win32icon:Yuetuan.ico','/resource:Yuetuan.png,Yuetuan.png','/resource:Panel.xaml,Panel.xaml','/resource:Yuetuan.ico,Yuetuan.ico',"/out:$OutFile")
    foreach($ref in $refs){ $params+="/reference:$fx\$ref" }
    if($TestBuild){$params+=@('/main:Yuetuan.Test','/define:TEST','Tests.cs')}
    $params+=@('Pet.config.cs','KeyInput.cs','Colors.cs','Motion.cs','Orbit.cs','Expression.cs','Paint.cs','Native.cs','Menu.cs','Panel.cs','ColorPage.cs','GameMode.cs','GamePage.cs','StartupLink.cs','Program.cs')
    & $compiler @params
    if($LASTEXITCODE){throw "C# build failed ($LASTEXITCODE)"}
    Get-Item -LiteralPath $OutFile | Select-Object Name,Length
}finally{ Pop-Location }
