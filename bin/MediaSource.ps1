function Initialize-Cinema {
 if('Shiying.Cinema' -as [type]){return}
 foreach($name in 'Microsoft.Web.WebView2.Core','Microsoft.Web.WebView2.WinForms','Shiying.Media'){
  [void][Reflection.Assembly]::LoadFrom("$bin\$name.dll")
 }
}
function Get-CinemaFormat($track,$isVideo,$agent,$retryIndex){
 $servers=@((@($track.backup_url)+@($track.base_url)+@($track.baseUrl)) | Where-Object {$_ -match '^https://[a-zA-Z0-9.-]+\.(?:bilivideo\.com|bilivideo\.cn|mountaintoys\.cn|bilibili\.com)/'} | Select-Object -Unique)
 if(!$servers.Count){throw '未找到支持的 B 站媒体服务器。'}
 $fmt=@{
  url=$servers[$retryIndex % $servers.Count]
  format_id="$($track.id)-$($track.codecs.Split('.')[0])"
  protocol='https';http_headers=@{'Referer'='https://www.bilibili.com/';'User-Agent'=$agent}
  filesize=[long]$track.size
  tbr=[math]::Round($track.bandwidth/1000,1)
 }
 if($isVideo){
  $fmt.ext='mp4';$fmt.vcodec=$track.codecs;$fmt.acodec='none';$fmt.width=$track.width;$fmt.height=$track.height
 }else{$fmt.ext='m4a';$fmt.vcodec='none';$fmt.acodec=$track.codecs}
 return $fmt
}
function Get-CinemaPlan($access,[int]$mode,[int]$retryIndex=0){
 if(!$access.Allowed){throw $access.Error}
 $media=$access.Play | ConvertFrom-Json
 if(!$media.dash -or !$media.dash.audio -or !$media.dash.video){throw '未提供可下载的无保护音视频轨道，请使用官方客户端。'}
 if($media.dash.duration -lt ($access.Duration-5)){throw '返回的媒体时长不足，已停止。'}
 $max=@(9999,1080,720,360,9999,9999,9999,480,9999)[$mode]
 $preset=Get-AudioPreset $mode
 $videos=@($media.dash.video | Where-Object {$_.height -le $max -and $_.codecs -match '^(avc1|hvc1|hev1|av01)' -and !$_.drm} | Sort-Object -Property @{Expression={[int]$_.height};Descending=$true},@{Expression={[int]($_.id -notin 125,126)};Descending=$true},@{Expression={[int]$_.id};Descending=$true},@{Expression={if($_.height -gt 1080){[int]($_.codecs -like 'hvc1*')}else{[int]($_.codecs -like 'avc1*')}};Descending=$true})
 $audio=$media.dash.audio | Where-Object {$_.codecs -like 'mp4a*' -and !$_.drm} | Sort-Object bandwidth -Descending | Select-Object -First 1
 if(!$audio -or !$videos.Count){throw '没有符合此画质上限的音视频组合，请选择自动画质。'}
 $video=$videos[0]
 $v=Get-CinemaFormat $video $true $access.Agent $retryIndex
 $a=Get-CinemaFormat $audio $false $access.Agent $retryIndex
 $info=@{id=$access.Episode;title=($access.Title -replace '[\\/]+','／');duration=$access.Duration;extractor='BiliBiliBangumi';extractor_key='BiliBiliBangumi';webpage_url="https://www.bilibili.com/bangumi/play/ep$($access.Episode)";formats=@($v,$a)}
 $labels=@{125='HDR';120='4K';116='1080P60';112='1080P 高码率';80='1080P';64='720P';32='480P';16='360P'}
 $quality=$labels[[int]$video.id]
 if(!$quality){$quality="$($video.height)p"}
 $sizes=@($media.dash.video | ForEach-Object {[int]$_.id} | Sort-Object -Descending -Unique | ForEach-Object {if($labels[$_]){$labels[$_]}})
 $bytes=if($preset){$a.filesize}else{$a.filesize+$v.filesize}
 $wire=[regex]::Replace(($info | ConvertTo-Json -Depth 8 -Compress),'[^\x00-\x7F]',[Text.RegularExpressions.MatchEvaluator]{param($m) '\u{0:x4}' -f [int][char]$m.Value})
 [pscustomobject]@{Json=$wire;AudioSize=$a.filesize;VideoSize=$v.filesize;AudioId=$a.format_id;VideoId=$v.format_id;Quality=$quality;Size=$bytes;Sizes=$sizes -join ' / ';Dimensions="$($v.width) × $($v.height)";Codec=(@{hvc1='H.265';hev1='H.265';avc1='H.264';av01='AV1'}[$v.vcodec.Split('.')[0]])}
}

function Show-FilmAccess([string]$key){
 Initialize-Cinema
 $session=[Shiying.Cinema]::Check($f,$key,$false)
 $f.SetAccount($session.Login,$session.Vip,$session.Account,$session.Region)
 if($session.Error){$status.Text=$session.Error}
 elseif($key -eq 'clear'){$status.Text='已退出内置影片账号。'}
 else{$status.Text="已核验    $($session.Account)   ·   $($session.Region)"}
 return $session
}
function Show-FilmAccount([string]$action){
 try{$null=Show-FilmAccess $action;if($hasChapters -and $action -ne 'clear'){Start-Video $true}elseif($hasChapters){Reset-Chapters}}catch{$status.Text='影片账号验证失败，请关闭旧登录窗口后重试。'}
}
function Get-FilmLink([string]$shortUrl){
 $request=[Net.HttpWebRequest]::Create($shortUrl)
 $request.Timeout=7000
 $request.AllowAutoRedirect=$false
 $request.UserAgent='Mozilla/5.0'
 if([Shiying.BiliNetwork]::Direct){$request.Proxy=$null}
 $reply=$request.GetResponse()
 try{
  $long=$reply.Headers['Location']
  $canonical=Get-BiliVideoUrl $long
  if($canonical){return $canonical}
  throw '请从 B 站复制完整的视频或影片链接。'
 }finally{$reply.Dispose()}
}
function Get-FilmDescription($session,$plan){
 $duration=[timespan]::FromSeconds($session.Duration)
 $mb=if($plan.Size -ge 1000000000){($plan.Size/1000000000).ToString('N2')+' GB'}else{($plan.Size/1000000).ToString('N1')+' MB'}
 $preset=Get-AudioPreset $q.SelectedIndex
 if($preset){
  $detail=if($preset.Kbps){"输出约 $(Format-MediaSize ($session.Duration*$preset.Kbps*125.0))"}elseif($preset.Extension -eq 'wav'){'未压缩音频，每小时约 635–691 MB'}else{'保留原音轨时大小与下载量接近'}
  return @("$($session.Title)    ·    $duration","$($session.Region)   ·   $($session.Account)   ·   ep$($session.Episode)","下载音轨    $mb","$($q.Text)    ·    $detail") -join [Environment]::NewLine
 }
 $resolution="$($plan.Quality)   ·   $($plan.Dimensions)   ·   $($plan.Codec)"
 return @("$($session.Title)    /    正片    ·    $duration","$($session.Region)   ·   $($session.Account)   ·   ep$($session.Episode)","可选    $($plan.Sizes)","当前    $resolution    ·    源文件约 $mb") -join [Environment]::NewLine
}
function Test-FilmDuration([string]$path,[int]$seconds,[bool]$audioOnly){
 if(!$path -or !(Test-Path -LiteralPath $path -PathType Leaf)){return $false}
 $cfg=[Diagnostics.ProcessStartInfo]::new("$bin\ffmpeg.exe",('-hide_banner -nostdin -i "{0}"' -f $path))
 $cfg.CreateNoWindow=$true
 $cfg.UseShellExecute=$false
 $cfg.RedirectStandardError=$true
 $check=[Diagnostics.Process]::Start($cfg)
 try{
  $report=$check.StandardError.ReadToEnd()
  $check.WaitForExit()
  if($report -notmatch 'Audio:' -or (!$audioOnly -and $report -notmatch 'Video:')){return $false}
  if($report -notmatch 'Duration:\s*(\d+:\d+:\d+)'){return $false}
  return ([timespan]::Parse($Matches[1]).TotalSeconds -ge ($seconds-5))
 }finally{$check.Dispose()}
}
