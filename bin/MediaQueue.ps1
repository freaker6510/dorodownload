# Chapter list and serial download queue. Persist IDs only, never signed media addresses.
$script:hasChapters=$false
$script:runningQueue=$false
$script:editingChecks=$false
$script:restoreIds=@()
$script:queueRows=@()
$script:queuePos=0
$script:queueFailures=0
$script:queueGood=0
$script:queueSkipped=0
$script:offerLogin=$false
function Set-ChapterLayout([bool]$visible){
 $script:hasChapters=$visible
 $f.SetList($visible)
}
function Reset-Chapters {
 if($runningQueue){return}
 if($hasChapters){Set-ChapterLayout $false}
 $chapters.Items.Clear()
 $script:restoreIds=@()
 $script:filmText=''
 $script:queueRows=@()
 $script:offerLogin=$false
 $go.Text='开始下载'
 $go.Enabled=$true
}
function Update-Checks {
 if(!$hasChapters -or $runningQueue -or $editingChecks){return}
 $count=$chapters.CheckedItems.Count
 $ready=@($chapters.CheckedItems | Where-Object {$_.Tag.State -in '待选择','网页待核验'}).Count
 $summary.Text="已勾选 $count / $($chapters.Items.Count) 集     ·     可排队 $ready 集     ·     受限 $($count-$ready) 集"
 if($completedDirectory -and !$ready){Show-CompletedDirectoryAction $completedDirectory;return}
 if($ready){$script:completedDirectory=$null}
 $go.Enabled=$ready -gt 0
 $go.Text=if($ready){"下载选中  ($ready)"}elseif($count){'选中集数受限'}else{'请勾选集数'}
 $script:offerLogin=!$ready -and !$f.IsLoggedIn -and @($chapters.CheckedItems | Where-Object {$_.Tag.State -in '需登录','需大会员'}).Count -gt 0
 if($offerLogin){$go.Enabled=$true;$go.Text='扫码登录 B 站'}
}
function Set-Checks([string]$kind){
 if($runningQueue){return}
 $script:editingChecks=$true
 $chapters.BeginUpdate()
 try{
  foreach($item in $chapters.Items){
   if($kind -eq 'invert'){$item.Checked=!$item.Checked}
   else{$item.Checked=$kind -eq 'all'}
  }
 }finally{$chapters.EndUpdate();$script:editingChecks=$false}
 Update-Checks
}
$chapters.Add_ItemChecked({Update-Checks})
$selectAll.Add_Click({Set-Checks 'all'})
$invert.Add_Click({Set-Checks 'invert'})
$unselect.Add_Click({Set-Checks 'none'})
function Show-Chapters($access){
 $selected=@($restoreIds)
 if($hasChapters){$selected=@($chapters.CheckedItems|ForEach-Object {$_.Tag.Id})}
 elseif(!$selected.Count -and $access.Episode){$selected=@($access.Episode)}
 $script:editingChecks=$true
 $chapters.BeginUpdate()
 try{
  $chapters.Items.Clear()
  $seriesName.Text="$($access.Series)    ·    共 $($access.Chapters.Count) 集"
  $canQueue=0
  foreach($entry in $access.Chapters){
   $label=if($entry.Number -match '^\d+$'){"第 $($entry.Number) 集"}else{$entry.Number}
   $row=New-Object Windows.Forms.ListViewItem($label)
   $row.Tag=$entry
   $title=if($entry.Name){$entry.Name}else{$access.Series}
   $null=$row.SubItems.Add($title)
   $duration=if($entry.Seconds){[timespan]::FromSeconds($entry.Seconds).ToString()}else{'—'}
   $null=$row.SubItems.Add($duration)
   $parsed=$entry.State -in '待选择','网页待核验'
   $parseStatus=if($parsed){'解析成功'}elseif($entry.State -in '需登录','需大会员'){$entry.State}else{'解析失败'}
   $null=$row.SubItems.Add($parseStatus)
   $row.UseItemStyleForSubItems=$false
   $row.SubItems[3].ForeColor=if($parsed){$canQueue++;[Drawing.Color]::Teal}else{[Drawing.Color]::Sienna}
   $detail=if($parsed){'解析成功，下载前会核对所选画质和正片时长'}else{$entry.State}
   $row.ToolTipText="$title    ·    ep$($entry.Id)    ·    $detail"
   $row.Checked=$selected -contains $entry.Id
   $null=$chapters.Items.Add($row)
  }
  Set-ChapterLayout $true
 }finally{$chapters.EndUpdate();$script:editingChecks=$false}
 $script:restoreIds=@()
 $status.Text=if($access.Chapters.State -contains '网页待核验'){'已解析选集    ·    下载前会逐集核验权限与时长'}elseif($canQueue){"共 $($chapters.Items.Count) 集，$canQueue 集解析成功。下载前将逐集核验。"}else{'解析失败。将鼠标停在集数上查看原因。'}
 if(!$canQueue -and ($access.Chapters.State -contains '需登录' -or $access.Chapters.State -contains '需大会员')){
  $status.Text=if(!$f.IsLoggedIn){'已解析选集    ·    请先登录 B 站，登录后保留勾选'}else{'已解析选集    ·    当前账号缺少大会员权限'}
 }
 if($Test){$log.Text=($chapters.Items | ForEach-Object {"$($_.Text)  $($_.SubItems[1].Text)  $($_.SubItems[2].Text)  $($_.SubItems[3].Text)"}) -join [Environment]::NewLine}
 Update-Checks
 if($chapters.CheckedItems.Count){$chapters.CheckedItems[0].EnsureVisible()}
}
function Set-QueueLock([bool]$locked){
 foreach($ctl in @($selectAll,$invert,$unselect,$chapters,$probe,$paste,$browse,$q,$folder,$url,$auth)){$ctl.Enabled=!$locked}
 $f.AcceptButton=if(!$locked){$probe}else{$null}
}
function Set-RowResult($item,[string]$text,[string]$color){
 $item.SubItems[3].Text=$text
 $item.SubItems[3].ForeColor=[Drawing.ColorTranslator]::FromHtml($color)
 $item.ToolTipText="$($item.SubItems[1].Text)    ·    $text"
}
function Save-QueueState {
 $ids=@($queueRows | Where-Object {$_.Checked} | ForEach-Object {$_.Tag.Id})
 @{url=$url.Text;folder=$folder.Text;mode=$q.SelectedIndex;pending=($ids.Count -gt 0);episodes=$ids} |
  ConvertTo-Json | Set-Content -LiteralPath $state -Encoding UTF8
}
function End-Queue([bool]$pause){
 $script:runningQueue=$false
 Set-QueueLock $false
 Update-Checks
 if($pause){
  $go.Text='继续选中任务'
  $status.Text='队列已暂停。保留分段文件后可继续。'
 }else{
  $status.Text="队列结束    ·    完成 $queueGood 集    ·    失败 $queueFailures 集    ·    跳过 $queueSkipped 集"
  if($queueFailures){$go.Text='重试未完成集数'}
  elseif($queueGood -gt 0){Show-CompletedDirectoryAction $queueCompletedDirectory}
 }
 Save-QueueState
}
function Next-Chapter {
 while($queuePos -lt $queueRows.Count){
  $row=$queueRows[$queuePos]
  $row.EnsureVisible()
  Set-RowResult $row '正在解析' '#075FCA'
  $summary.Text="第 $($queuePos+1) / $($queueRows.Count) 项    ·    $($row.Text)    $($row.SubItems[1].Text)"
  $f.Refresh()
  try{
   Start-Video $false "https://www.bilibili.com/bangumi/play/ep$($row.Tag.Id)"
   if($timer.Enabled){
    Set-RowResult $row '下载中' '#075FCA'
    $go.Text='暂停队列'
    return
   }
   $reason=$status.Text
  }catch{$reason=$_.Exception.Message}
  Set-RowResult $row '解析失败' '#A04C12'
  $row.ToolTipText="解析失败，$reason"
  $script:queueFailures++
  $script:queuePos++
 }
 End-Queue $false
}
function Start-ChapterQueue {
 $script:queueRows=@($chapters.CheckedItems | Where-Object {$_.Tag.State -in '待选择','网页待核验'})
 if(!$queueRows.Count){Update-Checks;return}
 $script:queueCompletedDirectory=$null
 $script:queueSkipped=$chapters.CheckedItems.Count-$queueRows.Count
 $script:queuePos=0
 $script:queueGood=0
 $script:queueFailures=0
 Save-QueueState
 $script:runningQueue=$true
 Set-QueueLock $true
 foreach($item in $queueRows){Set-RowResult $item '排队中' '#536880'}
 Next-Chapter
}
function Finish-Chapter {
 $row=$queueRows[$queuePos]
 if($paused -or $closing){
  Set-RowResult $row '已暂停' '#A04C12'
  End-Queue $true
  return
 }
 if($bar.Value -eq $bar.Maximum -and $job.ExitCode -eq 0){
  Set-RowResult $row '已完成' '#007569'
  $row.Checked=$false
  $script:queueCompletedDirectory=$jobDirectory
  $script:queueGood++
 }else{
  Set-RowResult $row '下载失败' '#A04C12'
  $row.ToolTipText=$status.Text
  $script:queueFailures++
 }
 $script:queuePos++
 Save-QueueState
 Set-QueueLock $true
 Next-Chapter
}
