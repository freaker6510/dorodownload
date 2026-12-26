# Structured download events for every source. Never infer the active stream from a filename.
$progressOptions=' --no-simulate --no-quiet --progress --progress-delta 0.25 --print "before_dl:SYPLAN|%(requested_formats.:.{format_id,filesize,filesize_approx})j|%(format_id)s|%(filesize)s|%(filesize_approx)s" --print "after_move:SYDONE=%(filepath)s" --progress-template "download:SYBYTES|%(info.format_id)s|%(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s"'

function Get-AudioPreset([int]$mode){
 switch($mode){
  4 {return @{Extension='mp3';Label='mp3';Rate='192K';Kbps=192}}
  5 {return @{Extension='m4a';Label='m4a';Rate='192K';Kbps=0}}
  6 {return @{Extension='wav';Label='wav';Rate='192K';Kbps=0}}
  8 {return @{Extension='mp3';Label='mp3-96k';Rate='96K';Kbps=96}}
 }
}
function Format-MediaSize([double]$bytes){
 if($bytes -ge 1000000000){return ('{0:0.00} GB' -f ($bytes/1000000000))}
 if($bytes -ge 1000000){return ('{0:0.0} MB' -f ($bytes/1000000))}
 if($bytes -ge 1000){return ('{0:0.0} KB' -f ($bytes/1000))}
 return "$([long]$bytes) B"
}
function New-TransferState([bool]$audioOnly,$plan){
 $x=@{AudioOnly=$audioOnly;Tracks=@{};Cursor=0L;Rate=0.0;Percent=0;Received=0L;Total=0L;
      Processing=$false;Output='';Messages=@();HasProgress=$false;Estimate=$false;FixedPlan=$false}
 if($null -ne $plan -and $plan.AudioId){
  $x.FixedPlan=$true
  $x.Tracks[$plan.AudioId]=@{Received=0L;Size=[long]$plan.AudioSize;Estimated=$false}
  if(!$audioOnly){$x.Tracks[$plan.VideoId]=@{Received=0L;Size=[long]$plan.VideoSize;Estimated=$false}}
 }
 return $x
}
function Add-TransferTrack($x,[string]$id,$exact,$approx){
 if(!$id -or $x.Tracks.ContainsKey($id)){return}
 $known=($exact -as [long]) -gt 0
 $size=if($known){[long]$exact}else{[long]($approx -as [long])}
 $x.Tracks[$id]=@{Received=0L;Size=$size;Estimated=!$known}
}
function Read-TransferLines($x,[string]$path,[bool]$done){
 # Advance only through complete UTF-8 lines, including short-lived events between timer ticks.
 try{
  $s=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
  try{
   $s.Position=$x.Cursor
   $available=$s.Length-$s.Position
   if($available -le 0){return}
   $buffer=New-Object byte[] $available
   $n=$s.Read($buffer,0,$buffer.Length)
   if(!$done){while($n -gt 0 -and $buffer[$n-1] -ne 10){$n--}}
   if(!$n){return}
   $x.Cursor+=$n
   $raw=[Text.Encoding]::UTF8.GetString($buffer,0,$n).TrimStart([char]0xfeff)
   return ($raw.TrimEnd([char[]]@(13,10)) -split '\r?\n')
  }finally{$s.Dispose()}
 }catch [IO.IOException]{if($done){throw}}
}
function Update-TransferState($x,[string[]]$events){
 foreach($line in $events){
  if(!$line){continue}
  if($line.StartsWith('SYPLAN|')){
   if($x.FixedPlan){continue}
   $meta=$line.Split('|')
   if($meta.Length -lt 5){continue}
   $formats=@()
   if($meta[1].StartsWith('[')){
    try{$formats=$meta[1] | ConvertFrom-Json}catch{$formats=@()}
   }
   foreach($t in $formats){Add-TransferTrack $x $t.format_id $t.filesize $t.filesize_approx}
   if(!$x.Tracks.Count){Add-TransferTrack $x $meta[2] $meta[3] $meta[4]}
   continue
  }
  if($line.StartsWith('SYDONE=')){$x.Output=$line.Substring(7);continue}
  if($line.StartsWith('SYBYTES|')){
   $fields=$line.Split('|')
   if($fields.Length -lt 7 -or !$fields[1]){continue}
   $id=$fields[1]
   if(!$x.Tracks.ContainsKey($id)){
    if($x.FixedPlan){continue}
    Add-TransferTrack $x $id $fields[4] $fields[5]
   }
   $t=$x.Tracks[$id]
   $doneBytes=[long]($fields[3] -as [long])
   $exact=[long]($fields[4] -as [long])
   $estimate=[long]($fields[5] -as [long])
   if($exact -gt 0 -and (!$x.FixedPlan -or !$t.Size)){$t.Size=$exact;$t.Estimated=$false}
   elseif($estimate -gt 0 -and !$t.Size){$t.Size=$estimate;$t.Estimated=$true}
   if($fields[2] -eq 'finished'){
    if($doneBytes -le 0){$doneBytes=$exact}
    if($doneBytes -gt 0 -and $t.Estimated){$t.Size=$doneBytes;$t.Estimated=$false}
   }
   # downloaded_bytes includes resumed bytes. Never add the same track twice.
   $t.Received=[math]::Max([long]$t.Received,$doneBytes)
   if($t.Size -gt 0 -and !$t.Estimated){$t.Received=[math]::Min([long]$t.Size,[long]$t.Received)}
   $speed=$fields[6] -as [double]
   if($speed -gt 0 -and $fields[2] -eq 'downloading'){
    if($x.Rate -gt 0){$x.Rate=$x.Rate*0.78+$speed*0.22}else{$x.Rate=$speed}
   }
   $x.HasProgress=$true
   continue
  }
  if($line -match '^\[(ExtractAudio|Merger|Fixup\w*|VideoConvertor|VideoRemuxer)\]'){$x.Processing=$true}
  if($line -notmatch '^(Deleting original file|\[download\] Destination:|\[info\])'){
   $x.Messages=@(($x.Messages+@($line))|Select-Object -Last 4)
  }
 }
 $seen=0L;$total=0L;$known=$x.Tracks.Count -gt 0;$approx=$false
 foreach($track in $x.Tracks.Values){
  $seen+=$track.Received
  if($track.Size -le 0){$known=$false}
  if($track.Estimated){$approx=$true}
  $total+=$track.Size
 }
 $x.Received=$seen
 $x.Total=if($known){$total}else{0L}
 $x.Estimate=$approx
 if($x.Total -gt 0){
  $tenths=[int][math]::Floor($seen*1000.0/$x.Total)
  $x.Percent=[math]::Max([int]$x.Percent,[math]::Min(999,$tenths))
 }
}
function Format-TransferStatus($x){
 $phase=if($x.AudioOnly){'音频下载'}else{'视频下载'}
 if($x.Processing){$phase=if($x.AudioOnly){'正在转换音频'}else{'正在合并视频'}}
 $parts=@($phase)
 if($x.Total -gt 0 -and !$x.Processing){$parts+=('{0:0.0}%' -f ($x.Percent/10.0))}
 $bytes=Format-MediaSize $x.Received
 if($x.Total -gt 0){
  $prefix=if($x.Estimate){'约 '}else{''}
  $bytes+=" / $prefix$(Format-MediaSize $x.Total)"
 }
 $parts+=$bytes
 if(!$x.Processing -and $x.Rate -gt 0){
  $parts+="$(Format-MediaSize $x.Rate)/s"
  if($x.Total -gt $x.Received){
   $eta=[math]::Ceiling(($x.Total-$x.Received)/$x.Rate)
   if($eta -lt 86400){
    $mask=if($eta -ge 3600){'hh\:mm\:ss'}else{'mm\:ss'}
    $parts+="剩余 $([timespan]::FromSeconds($eta).ToString($mask))"
   }
  }
 }
 return ($parts -join '  ·  ')
}

