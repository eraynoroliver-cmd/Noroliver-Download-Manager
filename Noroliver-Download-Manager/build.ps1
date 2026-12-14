Set-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /r:System.Drawing.dll Icon.cs
if($LASTEXITCODE){throw "Icon"}
& .\Icon.exe
& "$fx\csc.exe" /nologo /target:exe /optimize+ /out:NDMHost.exe /r:System.Web.Extensions.dll Host.cs
if($LASTEXITCODE){throw "Host"}
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /out:NDM.exe /win32icon:NDM.ico /resource:NDM.ico /r:System.Security.dll /r:System.Drawing.dll /resource:Main.xaml /r:System.Xaml.dll /r:System.Windows.Forms.dll "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" /r:System.Web.Extensions.dll App.cs Motor.cs Extra.cs
if($LASTEXITCODE){throw "Derleme başarısız"}


