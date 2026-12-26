$ErrorActionPreference='Stop'
$compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& "$PSScriptRoot\build-media.ps1"
Push-Location $PSScriptRoot
try{
 & $compiler /nologo /codepage:65001 /target:library /out:..\bin\Shiying.UI.dll /r:System.Web.Extensions.dll /r:..\bin\Shiying.Media.dll Palette.cs Controls.cs Preview.cs Studio.cs
 if($LASTEXITCODE){throw 'UI compilation failed'}
 [void][Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Shiying.UI.dll")
 [Shiying.UI.Branding]::WriteIco("$PSScriptRoot\..\app.ico")
 & $compiler /nologo /codepage:65001 /target:winexe /win32icon:..\app.ico /out:..\dorodownload.exe Launcher.cs
 if($LASTEXITCODE){throw 'Launcher compilation failed'}
}finally{Pop-Location}



