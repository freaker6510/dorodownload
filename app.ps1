param([switch]$Test,[int]$Mode=3,[switch]$PauseTest,[string]$Sample,[switch]$Inspect)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$bin="$PSScriptRoot\bin"
$env:Path="$bin;$env:Path"
. "$bin\MediaSource.ps1"
. "$bin\TransferProgress.ps1"
Initialize-Cinema
[void][Reflection.Assembly]::LoadFrom("$bin\Shiying.UI.dll")
$f=[Shiying.UI.Studio]::new($bin,"$PSScriptRoot\app.ico")
$f.AutoPreview=!$Test
$auth=$f.Account

$url=$f.UrlBox
$folder=$f.FolderBox
$folder.Text=[IO.Path]::Combine([Environment]::GetFolderPath('MyVideos'),'拾影')
$paste=$f.PasteButton
$probe=$f.Analyze
$browse=$f.Browse
$q=$f.Formats
$go=$f.Go
$open=$f.OpenFolder
$status=$f.Message
$status.Text='就绪'
$log=$f.Log
$summary=$f.Summary
$seriesName=$f.SeriesName
$chapters=$f.Chapters
$selectAll=$f.All
$invert=$f.Invert
$unselect=$f.None
$bar=[pscustomobject]@{Value=0;Maximum=1000}
function Set-TransferProgress([int]$value){
 $bar.Value=[math]::Max(0,[math]::Min($bar.Maximum,$value))
 $f.ProgressValue=$bar.Value
}
$accountMenu=New-Object Windows.Forms.ContextMenuStrip
$accountMenu.Font=$f.Font
$auth.Text='账号'
$biliMenu=$accountMenu.Items.Add('哔哩哔哩')
$youtubeMenu=$accountMenu.Items.Add('YouTube')
$checkFilm=$biliMenu.DropDownItems.Add('检查登录状态')
$webLogin=$biliMenu.DropDownItems.Add('官方扫码登录')
$clearFilm=$biliMenu.DropDownItems.Add('退出账号')
$advanced=$accountMenu.Items.Add('高级登录选项')
$advancedBili=$advanced.DropDownItems.Add('B 站普通投稿')
$advancedYoutube=$advanced.DropDownItems.Add('YouTube')
$checkFilm.Add_Click({Show-FilmAccount 'account'})
$webLogin.Add_Click({Show-FilmAccount 'login'})
$clearFilm.Add_Click({
 if([Windows.Forms.MessageBox]::Show($f,'清除拾影内置影片登录及浏览数据？','退出影片账号','YesNo','Question','Button2') -eq 'Yes'){Show-FilmAccount 'clear'}
})
$importLogin=$advancedBili.DropDownItems.Add('普通投稿视频    /    导入登录文件…')
$forget=$advancedBili.DropDownItems.Add('普通投稿视频    /    清除导入记录')
$null=$accountMenu.Items.Add([Windows.Forms.ToolStripSeparator]::new())
$youtubeLogin=$advancedYoutube.DropDownItems.Add('YouTube · 导入本次登录文件…')
$youtubeClear=$youtubeMenu.DropDownItems.Add('退出账号')
$youtubeWeb=$youtubeMenu.DropDownItems.Insert(0,[Windows.Forms.ToolStripMenuItem]::new('打开官方登录'))
$youtubeWeb=$youtubeMenu.DropDownItems[0]
$youtubeWeb.Add_Click({
 try{
  $rows=[Shiying.YoutubeAccount]::Open($f,$false)
  if(!$rows.Count){return}
  $script:youtubeRows=$rows
  $f.SetYoutubeLogin($true)
  $youtubeClear.Enabled=$true
  $status.Text='已读取 YouTube 登录状态，可以重新分析或下载'
 }catch{$status.Text='无法打开 YouTube 登录，请检查网络和 WebView2'}
})
$youtubeClear.Enabled=$false
$youtubeLogin.Add_Click({
 $dialog=New-Object Windows.Forms.OpenFileDialog
 $dialog.Title='选择你自己的 YouTube Netscape 登录文件'
 $dialog.Filter='Cookies (*.txt)|*.txt'
 try{
  if($dialog.ShowDialog($f) -ne 'OK'){return}
  if((Get-Item -LiteralPath $dialog.FileName).Length -gt 1MB){throw 'Invalid file'}
  $rows=@(Get-Content -LiteralPath $dialog.FileName -Encoding UTF8 | Where-Object {
   $_ -match '^(?:#HttpOnly_)?\.?(?:[a-z0-9-]+\.)*youtube\.com\t(?:TRUE|FALSE)\t/[^\t]*\t(?:TRUE|FALSE)\t\d+\t[^\t]+\t[^\t]*$'
  })
  if(!$rows.Count){throw 'No YouTube rows'}
  $script:youtubeRows=$rows
  $f.SetYoutubeLogin($true)
  $youtubeClear.Enabled=$true
  $status.Text='已导入 YouTube 登录文件，点击分析或下载重试'
 }catch{$status.Text='无法导入，请选择包含 YouTube 登录记录的 Netscape 文件'}finally{$dialog.Dispose()}
})
$youtubeClear.Add_Click({
 try{
  $cleared=([Shiying.YoutubeAccount]::Open($f,$true) -as [string[]])
  if($null -eq $cleared){return}
 }catch{$status.Text='无法退出 YouTube 账号，请重试';return}
 $script:youtubeRows=$null
 $f.SetYoutubeLogin($false)
 $youtubeClear.Enabled=$false
 $status.Text='已清除本次 YouTube 登录'
})
$vault=Join-Path $env:LOCALAPPDATA 'Shiying-login.dat'
function Save-Login([string]$row){
 $cipher=ConvertFrom-SecureString (ConvertTo-SecureString $row -AsPlainText -Force)
 [IO.File]::WriteAllText($vault,$cipher)
}
function Restore-Login {
 if(!(Test-Path -LiteralPath $vault)){return}
 try{
 $secure=ConvertTo-SecureString ([IO.File]::ReadAllText($vault))
 $cred=[PSCredential]::new('local',$secure)
 Confirm-BiliLogin @($cred.GetNetworkCredential().Password)
 }catch{$status.Text='无法解密本机登录，请重新导入或清除登录。'}
}
$forget.Add_Click({
 Clear-BiliLogin
 try{
 if(Test-Path -LiteralPath $vault){Remove-Item -LiteralPath $vault -ErrorAction Stop}
 $status.Text='已清除普通投稿视频的登录记录。影片登录不受影响。'
 }catch{$status.Text='无法删除本机登录文件，请检查文件权限。'}
})
$auth.Add_Click({$accountMenu.Show($auth,0,$auth.Height)})
function Clear-BiliLogin {
 $script:cookieFile=$null
 $f.SetBiliUpload($false,$false)
 $script:loginRows=$null
 $importLogin.Text='普通投稿视频    /    导入登录文件…'
 $go.Text='开始下载'
 $log.Clear()
}

function Confirm-BiliLogin([string[]]$rows){
 $f.UseWaitCursor=$true
 $status.Text='正在向 B 站核实登录状态…'
 $f.Refresh()
 try{
 $req=[Net.HttpWebRequest]::Create('https://api.bilibili.com/x/web-interface/nav')
 $req.AllowAutoRedirect=$false
 $req.Timeout=7000
 $req.ReadWriteTimeout=7000
 $req.UserAgent='Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36'
 if([Shiying.BiliNetwork]::Direct){$req.Proxy=$null}
 $req.CookieContainer=New-Object Net.CookieContainer
 foreach($row in $rows){
 $fields=($row -replace '^#HttpOnly_','').Split([char]9)
 if($fields.Count -ne 7 -or $fields[0] -notmatch '^\.?(?:[a-z0-9-]+\.)*bilibili\.com$'){throw 'invalid'}
 if($fields[5] -ne 'SESSDATA'){continue}
 if([long]$fields[4] -gt 0 -and [long]$fields[4] -le [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()){throw 'expired'}
 $cookie=New-Object Net.Cookie('SESSDATA',$fields[6],$fields[2],$fields[0])
 $cookie.Secure=$true
 $req.CookieContainer.Add($cookie)
 }
 $response=$req.GetResponse()
 try{
 $reader=New-Object IO.StreamReader($response.GetResponseStream(),[Text.Encoding]::UTF8)
 $result=$reader.ReadToEnd() | ConvertFrom-Json
 }finally{$response.Dispose()}
 if($result.code -eq -101){throw 'expired'}
 if($result.code -ne 0 -or !$result.data.isLogin){throw 'unknown'}
 $kind=if($result.data.vipStatus -eq 1){'大会员'}elseif($null -eq $result.data.vipStatus){'会员状态未知'}else{'普通账号'}
 $script:loginRows=@($rows | Where-Object {$_ -match "\tSESSDATA\t"} | Select-Object -Last 1)
 $script:cookieFile=$true
 $f.SetBiliUpload($true,($result.data.vipStatus -eq 1))
 $importLogin.Text="普通投稿视频    /    $kind · 重新导入…"
 $log.Clear()
 if(!$last.pending -and !$completedDirectory){$go.Text='开始下载'}
 $status.Text="普通投稿视频已登录 · $kind。电影使用内置影片账号。"
 }catch{
 $reason=$_.Exception.Message
 Clear-BiliLogin
 $status.Text=switch($reason){
 'expired' {'登录已失效，请重新导入有效的 B 站登录文件'}
 'invalid' {'文件格式错误，请使用仅含 B 站信息的 Netscape 文件'}
 default {'未能验证账号，未启用登录。请检查网络和登录文件。'}
 }
 }finally{$f.UseWaitCursor=$false}
}

$importLogin.Add_Click({
 $dialog=New-Object Windows.Forms.OpenFileDialog
 $dialog.Title='选择仅含 bilibili.com 的 Netscape Cookies 文件，可选择加密保存'
 $dialog.Filter='Cookies (*.txt)|*.txt'
 if($dialog.ShowDialog() -eq 'OK'){
 try{
 $entries=@(Get-Content -LiteralPath $dialog.FileName | Where-Object {$_ -and $_ -notmatch '^#(?!HttpOnly_)'})
 if(!$entries.Count -or ($entries -notmatch '^(?:#HttpOnly_)?\.?(?:[a-z0-9-]+\.)*bilibili\.com\t') -or !($entries -match '\tSESSDATA\t')){throw '请选择仅包含 B 站登录信息的 Netscape 格式 Cookies 文件'}
 $sessions=@($entries | Where-Object {$_ -match '\tSESSDATA\t'})
 if($sessions.Count -ne 1){$status.Text='发现多个登录记录，请选择单个账号的文件。';return}
 Confirm-BiliLogin $sessions
 if($cookieFile){
 try{
 if([Windows.Forms.MessageBox]::Show($f,'使用当前 Windows 账户加密保存下载器登录？选择“否”将清除旧记录，仅本次使用。','记住 B 站登录','YesNo','Question','Button2') -eq 'Yes'){
 Save-Login $loginRows[0]
 $status.Text='已验证并加密保存，下次打开时自动验证。'
 }else{
 if(Test-Path -LiteralPath $vault){Remove-Item -LiteralPath $vault}
 $status.Text='已验证，仅本次运行使用。'
 }
 }catch{$status.Text='本次已登录，无法更新本机记录，旧记录可能仍在。'}
 }
 }catch{$status.Text='无法读取文件。请选择只含 B 站登录信息的 Netscape 格式文件。'}
 }
 $dialog.Dispose()
})
$script:completedDirectory=$null
function Show-CompletedDirectoryAction([string]$directory){
 $script:completedDirectory=$directory
 $go.Text='打开目录'
 $go.Enabled=$true
}
$probe.Add_Click({
 try{
  if(!$f.Info){$f.Schedule()}
  Start-Video $true
 }catch{$status.Text=$_.Exception.Message}finally{if(!$timer.Enabled -and $completedDirectory){Show-CompletedDirectoryAction $completedDirectory}}
})
$paste.Add_Click({
 try{
  $clip=[Windows.Forms.Clipboard]::GetText().Trim() -replace '[\r\n]+',' '
  if(!$clip){$status.Text='剪贴板中没有链接。';return}
  if($url.Text -eq $clip){$f.Schedule()}else{$url.Text=$clip}
  $url.Focus() | Out-Null
  $url.SelectAll()
 }catch{$status.Text='暂时无法读取剪贴板，请按 Ctrl + V 粘贴。'}
})
$browse.Add_Click({
 $d=New-Object Windows.Forms.FolderBrowserDialog
 try{
  if([IO.Directory]::Exists($folder.Text)){$d.SelectedPath=$folder.Text}
  if($d.ShowDialog($f) -eq 'OK'){$folder.Text=$d.SelectedPath}
 }finally{$d.Dispose()}
})
$open.Add_Click({try{Invoke-Item -LiteralPath ([IO.Directory]::CreateDirectory($folder.Text).FullName)}catch{$status.Text=$_.Exception.Message}})
. "$bin\MediaQueue.ps1"
$f.AcceptButton=$probe
$timer=New-Object Windows.Forms.Timer
$url.Add_TextChanged({
 if(!$timer.Enabled){
  $script:completedDirectory=$null
  Reset-Chapters
  Set-TransferProgress 0
  $log.Clear()
  $status.Text=if($url.Text.Trim()){'按 Enter 分析画质，或直接开始下载'}else{'就绪'}
 }
})
$f.Add_PreviewReady({
 try{
  if($timer.Enabled -or $runningQueue -or $hasChapters -or !$f.Info -or $probingNow){return}
  $metadata=$f.Info
  if($metadata.Chapters.Count -gt 1){Show-Chapters $metadata}
  elseif(!$log.Text -and $bar.Value -eq 0 -and $go.Text -eq '开始下载'){$status.Text='解析成功    ·    '+$metadata.Platform}
 }catch{$status.Text='选集加载失败，点击「分析视频」重试。'}
})
$timer.Interval=300
$state=Join-Path $env:LOCALAPPDATA 'Shiying-task.json'
if($Test){$state=Join-Path $PWD.Path 'test.json'}
if(Test-Path -LiteralPath $state){
 try{
 $last=Get-Content -LiteralPath $state -Raw -Encoding UTF8 | ConvertFrom-Json
 $folder.Text=$last.folder
 $q.SelectedIndex=$last.mode

 if($last.pending){
  $url.Text=$last.url;$go.Text='继续下载';$status.Text='已恢复上次任务，保持原格式和目录即可续传'
  if($last.episodes){$script:restoreIds=@($last.episodes);$go.Text='恢复选集'}
 }
 }catch{}
}
$q.Add_SelectedIndexChanged({
 if(!$timer.Enabled){
  if($filmText){$log.Clear()}
  $status.Text=switch($q.SelectedIndex){
   4 {'MP3 192 kbps    ·    输出约 86 MB / 小时'}
   6 {'WAV 未压缩    ·    立体声每小时约 635–691 MB，节省空间可选 MP3'}
   8 {'MP3 96 kbps    ·    输出约 43 MB / 小时，进度条显示源文件下载量'}
   default {'格式已更新'}
  }
 }
})
function Save-Task($pending){
 if($runningQueue){return}
 @{url=$url.Text;folder=$folder.Text;mode=$q.SelectedIndex;pending=$pending} | ConvertTo-Json | Set-Content -LiteralPath $state -Encoding UTF8
}
function Pause-Task {
 if(!$job.HasExited){
 $script:paused=$true
 $go.Enabled=$false
 $status.Text='正在保留下载进度…'
 $null=Start-Process -FilePath "$env:SystemRoot\System32\taskkill.exe" -ArgumentList "/PID $($job.Id) /T /F" -WindowStyle Hidden -Wait
 }
}
function Get-BiliVideoUrl([string]$text) {
 # Keep the original input visible. Only a numeric part selection affects playback.
 $clean=([Net.WebUtility]::HtmlDecode($text) -replace '\\([?&])','$1') -replace '[\u200B-\u200D\uFEFF]',''
 $show=[regex]::Match($clean,'(?i)(?<![a-z0-9._/-])(?:https?://)?(?:(?:www|m)\.)?bilibili\.com/bangumi/play/((?:ss|ep)[0-9]+)(?![a-z0-9])')
 if($show.Success){return 'https://www.bilibili.com/bangumi/play/'+$show.Groups[1].Value.ToLowerInvariant()}
 $video=[regex]::Match($clean,'(?i)(?<![a-z0-9._/-])(?:https?://)?(?:(?:www|m)\.)?bilibili\.com/video/(?<id>BV[a-z0-9]{10}|av[0-9]+)(?![a-z0-9])/?(?:\?(?<query>[^#\s<>()]*))?')
 if(!$video.Success){return}
 $id=$video.Groups['id'].Value -creplace '^bv','BV'
 $canonical="https://www.bilibili.com/video/$id/"
 $part=[regex]::Match($video.Groups['query'].Value,'(?:^|&)p=([1-9][0-9]*)(?:&|$)')
 if($part.Success){$canonical+="?p=$($part.Groups[1].Value)"}
 return $canonical
}
function Start-Video([bool]$analyze=$false,[string]$chapterUrl='') {
 $script:probing=$analyze
 $script:paused=$false
 $script:closing=$false
 $source=if($chapterUrl){$chapterUrl}else{$f.NormalizedLink()}
 if(!$source){throw '请粘贴 YouTube 视频、X 推文或 B 站视频链接'}
 $link=[regex]::Match($source,'(?i)https?://[a-zA-Z0-9./_?&=%#-]+').Value
 $bili=Get-BiliVideoUrl $source
 $extra=''
 if($link -match '^https?://(?:(?:(?:www|m|music)\.)?youtube\.com/(?:watch\?(?:[^#]*&)?v=|shorts/|live/|embed/)|youtu\.be/)([a-zA-Z0-9_-]{11})(?:[?&#/]|$)'){
 $target="https://www.youtube.com/watch?v=$($Matches[1])"
 $script:site='YouTube'

 }elseif($link -match '^https?://(?:(?:www|mobile|m)\.)?(?:x|twitter)\.com/([a-z0-9_]+|i/web)/status/([0-9]+)(/video/[1-9][0-9]*)?(?:[/?#]|$)'){
 $target="https://twitter.com/$($Matches[1])/status/$($Matches[2])$($Matches[3])"
 $script:site='X / Twitter'
 }elseif($bili){
 $target=$bili
 $script:site='哔哩哔哩'
 }elseif($link -match '^https?://b23\.tv/([a-z0-9_-]+)(?:[/?#]|$)'){
 $target=Get-FilmLink "https://b23.tv/$($Matches[1])"
 $script:site='哔哩哔哩'
 }else{throw '请粘贴 YouTube 视频、X 推文或 B 站视频链接'}

 $script:currentTarget=$target
 $script:season=$target -match '/bangumi/play/ss'
 $script:cookieTemp=$null
 $script:film=$target -match '/bangumi/play/(?:ss|ep)\d+$'
 $script:filmText=''
 $preset=Get-AudioPreset $q.SelectedIndex
 $script:audioOnly=$null -ne $preset
 $plan=$null
 $script:filmDonePath=$null
 if($film){
  Set-TransferProgress 0
  $log.Clear()
  $status.Text='正在核对账号和正片完整性…'
  $f.Refresh()
  $lookup=$target.Split('/')[-1]
  if(!$chapterUrl){$lookup="list$lookup"}
  $script:probingNow=$true
  try{$session=Show-FilmAccess $lookup}finally{$script:probingNow=$false}
  if(!$chapterUrl -and !$f.Info -and $session.Title){$f.Fallback($session.Title,'','',$target,$site)}
  if(!$chapterUrl -and $session.Chapters.Count -gt 1){Show-Chapters $session;return}
  if(!$chapterUrl -and $hasChapters){Reset-Chapters}
  $go.Text='开始下载'
  if(!$session.Allowed){
   $log.Text="$($session.Title)    $($session.Region)    $($session.Account)"+[Environment]::NewLine+$session.Error
   return
  }
  if($script:retryFilm -ne $target){$script:serverIndex=0}
  $plan=Get-CinemaPlan $session $q.SelectedIndex ([int]$script:serverIndex)
  $script:filmText=Get-FilmDescription $session $plan
  $log.Text=$filmText
  $script:filmSeconds=$session.Duration
  if($plan.Size -le 0){throw '无法读取影片文件大小，请重新分析。'}
  $status.Text=if($session.WebOnly){'官方未开放离线下载。仅保存你有权保存的无保护网页内容。'}else{'解析成功    ·    已确认完整正片'}
  if($analyze){return}
 }
 if($site -eq '哔哩哔哩'){
  $useDirect=if($film){$session.Direct}else{[Shiying.BiliNetwork]::Direct}
  if($useDirect){$extra='--proxy ""'}
 }
 $dir=if($analyze){$bin}else{[IO.Directory]::CreateDirectory($folder.Text.Trim()).FullName}
 $limit=@('','[height<=1080]','[height<=720]','[height<=360]','','','','[height<=480]','')[$q.SelectedIndex]
 $script:transfer=New-TransferState $audioOnly $plan
 if($film){Update-TransferState $transfer @()}
 $script:outLog=$null
 $script:errLog=$null
 $fmt='-f "bv[ext=mp4]{0}+ba[ext=m4a]/b[ext=mp4]{0}" -o "%(title).100s [%(id)s] [%(height)sp].%(ext)s"' -f $limit
 if($site -eq '哔哩哔哩'){$fmt='-f "bv[ext=mp4]{0}+ba[ext=m4a]/b[ext=mp4]{0}/bv[ext=mp4]{0}" --merge-output-format mp4 -o "%(title).100s [%(id)s] [%(height)sp].%(ext)s"' -f $limit}
 if($audioOnly){
 $audioArgs='-x --audio-format {0} --audio-quality {1}' -f $preset.Extension,$preset.Rate
 $fmt='-f "ba[ext=m4a]/ba/b[height<=360]/b" {0} -o "%(title).100s [%(id)s] [{1}].%(ext)s"' -f $audioArgs,$preset.Label
 }
 if($PauseTest){$fmt+=' --limit-rate 800K'}
 if($analyze){$fmt='--simulate --print "%(title,id)j" --print "%(uploader,channel|-)j" --print "%(duration_string|-)s" --print "%(formats.:.{height,ext})j"'}else{Save-Task $true}
 $options='--ignore-config --encoding utf-8 --newline --no-playlist --playlist-items 1 --no-overwrites --abort-on-unavailable-fragments --windows-filenames --js-runtimes node --ffmpeg-location "{0}" {3} --continue --part --retries 10 --fragment-retries 10 {1} "{2}"' -f $bin,$fmt,$target,$extra
 if($film){
  $label=if($audioOnly){$preset.Label}else{$plan.Quality}
  $selector=if($audioOnly){'-f "ba" '+$audioArgs}else{'-f "bv+ba" --merge-output-format mp4'}
  $options='--ignore-config --encoding utf-8 --newline --no-playlist --no-overwrites --abort-on-unavailable-fragments --windows-filenames --ffmpeg-location "{0}" {1} --continue --part --http-chunk-size 8M --retries 5 --socket-timeout 15 {2} -o "%(title).100s [ep%(id)s] [正片 {3}].%(ext)s" --load-info-json -' -f $bin,$extra,$selector,$label
 }
 if(!$analyze){$options=$progressOptions+' '+$options}
 try{
 $script:outLog=[IO.Path]::GetTempFileName()
 $script:errLog=[IO.Path]::GetTempFileName()
 if($film){
 $script:job=[Shiying.MovieJob]::Start("$bin\yt-dlp.exe",$options,$dir,$plan.Json,$outLog,$errLog)
 }else{
 $activeRows=if($site -eq 'YouTube'){$youtubeRows}elseif($site -eq '哔哩哔哩' -and $cookieFile){$loginRows}
 if($activeRows){
 $script:cookieTemp=[IO.Path]::GetTempFileName()
 [IO.File]::WriteAllLines($cookieTemp,([string[]](@('# Netscape HTTP Cookie File')+$activeRows)),[Text.UTF8Encoding]::new($false))
 $options='--cookies "'+$cookieTemp+'" '+$options
 }
 $script:job=Start-Process -FilePath "$bin\yt-dlp.exe" -ArgumentList $options -WorkingDirectory $dir -WindowStyle Hidden -RedirectStandardOutput $outLog -RedirectStandardError $errLog -PassThru
 }
 }catch{
  foreach($tempFile in @($cookieTemp,$outLog,$errLog)){
   if($tempFile){Remove-Item -LiteralPath $tempFile -ErrorAction SilentlyContinue}
  }
  throw
 }
 $script:jobDirectory=$dir
 $null=$script:job.Handle
 Set-TransferProgress 0
 $status.Text=if($analyze){"正在获取 $site 视频信息…"}elseif($film){Format-TransferStatus $transfer}elseif($audioOnly){'音频下载    ·    正在连接…'}else{'视频下载    ·    正在连接…'}
 $log.Clear()
 $auth.Enabled=$false
 foreach($c in @($probe,$paste,$browse,$q,$folder,$url)){$c.Enabled=$false}
 $f.AcceptButton=$null
 $go.Text=if($analyze){'取消分析'}else{'暂停下载'}
 $timer.Start()
}
$go.Add_Click({try{
 if($timer.Enabled){Pause-Task}elseif($completedDirectory){Invoke-Item -LiteralPath $completedDirectory}elseif($hasChapters -and $offerLogin){Show-FilmAccount 'login'}elseif($hasChapters){Start-ChapterQueue}else{Start-Video}
}catch{$status.Text=$_.Exception.Message}})
$timer.Add_Tick({
 $done=$job.HasExited
 if($done){$job.WaitForExit()}
 if($probing){
  $lines=@(Get-Content -LiteralPath $outLog -Encoding UTF8 -Tail 6)
  if($done){$lines+=@(Get-Content -LiteralPath $errLog -Encoding UTF8 -Tail 3 | Where-Object {$_ -match 'ERROR'})}
 }else{
  $events=@(Read-TransferLines $transfer $outLog $done)
  if($done){$events+=@(Get-Content -LiteralPath $errLog -Encoding UTF8 -Tail 4 | Where-Object {$_ -match 'ERROR'})}
  if($events.Count){Update-TransferState $transfer $events}
  $script:filmDonePath=$transfer.Output
  if(!$paused -and ($transfer.HasProgress -or $transfer.Processing)){
   Set-TransferProgress $transfer.Percent
   $status.Text=Format-TransferStatus $transfer
   if($transfer.Processing){$go.Enabled=$false}
  }
  $details=@()
  if($filmText){$details+=$filmText}
  if($transfer.HasProgress -and !$done){$details+='已接收    '+(Format-MediaSize $transfer.Received)}
  if($done -and $job.ExitCode -ne 0){$details+=$transfer.Messages}
  elseif(!$film -and !$transfer.HasProgress){$details+=$transfer.Messages}
  $log.Text=$details -join [Environment]::NewLine
  if($runningQueue -and !$done){
   $itemStatus=if($transfer.Processing){'处理中'}elseif($transfer.Total -gt 0){'下载 {0:0.0}%' -f ($bar.Value/10.0)}else{'下载中'}
   $queueRows[$queuePos].SubItems[3].Text=$itemStatus
  }
 }
 if($done){
 $timer.Stop()
 $job.WaitForExit()
 if($site -eq 'YouTube' -and $youtubeRows -and $job.ExitCode -eq 0){$f.SetYoutubeLogin($true)}
 $auth.Enabled=$true
 $f.AcceptButton=$probe
 if($cookieTemp){Remove-Item -LiteralPath $cookieTemp -ErrorAction SilentlyContinue}
 $youtubeChallenge=$site -eq 'YouTube' -and !$paused -and $job.ExitCode -ne 0 -and (Select-String -LiteralPath $errLog -Pattern 'Sign in to confirm.*(bot|age)|LOGIN_REQUIRED' -Quiet)
 $preview=Select-String -LiteralPath $errLog -Pattern 'only preview|preview format|only a preview' -Quiet
 $go.Text='继续下载'
 if($probing){
 $go.Text='开始下载'
 if($paused){$status.Text='已取消分析'}
 elseif($job.ExitCode -eq 0 -and $lines.Count -ge 4){
 try{
 $title=($lines[0] | ConvertFrom-Json) -replace '\s+',' '
 $author=if($lines[1] -eq '-'){'未提供'}else{$lines[1] | ConvertFrom-Json}
 $heights=($lines[3] | ConvertFrom-Json) | Where-Object {$_.height -gt 0 -and $_.ext -ne 'mhtml'} | ForEach-Object {$_.height} | Sort-Object -Unique -Descending | ForEach-Object {"$($_)p"}
 $f.Fallback($title,$author,$lines[2],$currentTarget,$site)
 $log.Text="时长    $($lines[2])"+[Environment]::NewLine+"可用清晰度    $($heights -join ' / ')"
 if($Test){$log.Text="标题    $title"+[Environment]::NewLine+"作者    $author"+[Environment]::NewLine+$log.Text}
 $status.Text="$site  ·  解析成功，请选择下载格式"
 if($season){$status.Text='B 站季度页 · 默认第一集，指定剧集请粘贴 ep 链接'}
 if($preview){$status.Text='平台仅返回试看，请检查影片账号';$log.Text=$log.Text.Replace('时长    ','正片时长（非试看）    ');$go.Text='重新分析'}
 }catch{$log.Lines=[string[]]$lines;$status.Text='无法完整读取视频信息'}
 }else{$status.Text='解析失败，请检查链接、网络及视频访问权限';$log.Lines=[string[]]$lines}
 }
 elseif($paused){$status.Text='已暂停，保留临时文件即可续传'}
 elseif($film -and $job.ExitCode -eq 0 -and !(Test-FilmDuration $filmDonePath $filmSeconds $audioOnly)){
  $status.Text='无法确认正片时长或音轨，请检查保存目录。'
 }
 elseif($job.ExitCode -eq 0){
  $script:retryFilm=$null
  Set-TransferProgress $bar.Maximum
  $finishedType=if($audioOnly){'音频'}else{'视频'}
  $status.Text="${finishedType}下载完成    ·    点击「打开目录」查看文件"
  if($filmDonePath -and (Test-Path -LiteralPath $filmDonePath -PathType Leaf)){
   $written=Get-Item -LiteralPath $filmDonePath
   $status.Text="${finishedType}下载完成    ·    $(Format-MediaSize $written.Length)    ·    点击「打开目录」查看"
   $log.Text=(@($filmText,$written.Name) | Where-Object {$_}) -join [Environment]::NewLine
  }
  if(!$runningQueue -and !$preview){Show-CompletedDirectoryAction $jobDirectory}
  Save-Task $false
 }
 elseif($film){
  $script:retryFilm=$currentTarget
  $script:serverIndex=1+[int]$script:serverIndex
  $status.Text='下载中断，点击继续将重新验证并切换媒体服务器。'
 }else{$status.Text='下载中断，可点击继续下载重试'}
 if(!$probing -and $preview -and !$paused -and $job.ExitCode -eq 0){$status.Text='仅下载了试看片段，完整版需要相应会员权限'}
 foreach($c in @($probe,$go,$paste,$browse,$q,$folder,$url)){$c.Enabled=$true}
 if($Test){$script:resumeInfo=Get-Content -LiteralPath $outLog | Select-String 'Resuming'}
 Remove-Item -LiteralPath $outLog,$errLog -ErrorAction SilentlyContinue
 if($youtubeChallenge){
  $f.SetYoutubeLogin($false)
  $status.Text='YouTube 要求登录验证'
  $log.Text=if($youtubeRows){
   'YouTube 未接受当前会话。请打开「账号 → YouTube → 打开官方登录」，完成官方验证后重试。'
  }else{
   '请打开「账号 → YouTube → 打开官方登录」。登录完成后，再分析或下载。'
  }
 }
 if($runningQueue){Finish-Chapter}
 elseif($completedDirectory){Show-CompletedDirectoryAction $completedDirectory}
 if($closing){$f.Close()}
 }
})
$f.Add_FormClosing({if($timer.Enabled){$_.Cancel=$true;if($go.Enabled){$script:closing=$true;Pause-Task}else{$status.Text='正在处理，请稍候关闭'}}})
if($Test){
 if(!$last.pending){
 $folder.Text=$PWD.Path
 $url.Text='https://www.youtube.com/watch?v=LnvUySjpMHE'
 $q.SelectedIndex=$Mode
 }
 if($Sample){$url.Text=$Sample;$folder.Text=$PWD.Path;$q.SelectedIndex=$Mode}
 Start-Video $Inspect.IsPresent
 while($timer.Enabled){[Windows.Forms.Application]::DoEvents();if($PauseTest -and !$paused -and $bar.Value -ge 40){Pause-Task};Start-Sleep -Milliseconds 150}
 $status.Text
 $resumeInfo
 $log.Text
}else{
 $f.Add_Shown({
  $url.Focus() | Out-Null
  Restore-Login
  if($restoreIds.Count){
   try{Start-Video $true}catch{$status.Text='未能恢复选集，请重新分析。'}
  }else{
   if(Test-Path "$env:LOCALAPPDATA\Shiying\BiliWeb"){Show-FilmAccount 'account'}
   if($last.pending){$go.Text='继续下载'}
  }
 })
 [void]$f.ShowDialog()
}
