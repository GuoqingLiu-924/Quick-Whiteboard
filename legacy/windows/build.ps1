param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
[string[]]$flags = if ($Test) { '/define:TEST','/out:Whiteboard.test.exe' } else { '/out:Whiteboard.exe' }
& "$fx\csc.exe" @flags /nologo /codepage:65001 /target:winexe /optimize+ /reference:"$fx\WPF\PresentationCore.dll" /reference:"$fx\WPF\PresentationFramework.dll" /reference:"$fx\WPF\WindowsBase.dll" /reference:System.Windows.Forms.dll /reference:System.Xaml.dll /reference:System.Drawing.dll Whiteboard.cs
if ($LASTEXITCODE) { exit $LASTEXITCODE }
