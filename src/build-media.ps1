$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..\bin')
try{
 & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:library /out:Shiying.Media.dll /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll ..\src\BiliNetwork.cs ..\src\MediaCinema.cs ..\src\MovieJob.cs ..\src\YoutubeAccount.cs
 if($LASTEXITCODE){throw 'Compilation failed'}
}finally{Pop-Location}


