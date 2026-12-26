using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Shiying.UI {
 internal sealed class Surface:Panel{
  public Surface(){DoubleBuffered=true;BackColor=Color.White;ResizeRedraw=true;}
 }
 public sealed class Studio:Form {
  public readonly EntryBox UrlBox,FolderBox;
  public readonly AccountButton Account;
  public readonly ActionButton PasteButton,Analyze,Browse,OpenFolder,Go,All,Invert,None;
  public readonly FormatPicker Formats;
  public readonly Episodes Chapters;
  public readonly Label Message=new Label(),Summary=new Label(),SeriesName=new Label();
  public readonly TextBox Log=new TextBox();
  public Preview Info {get;private set;}
  public bool AutoPreview=true;
  public bool IsLoggedIn {get{return logged;}}
  public event EventHandler PreviewReady;
  readonly Surface editor=new Surface(),body=new Surface(),footer=new Surface(),header=new Surface();
  readonly ActionButton page,creator,copy;
  readonly ToolTip tips=new ToolTip{InitialDelay=380,ReshowDelay=120,AutoPopDelay=10000};
  readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer{Interval=470};
  readonly Font brand,heading,normal,small,bold,tiny;
  readonly string bin;
  readonly float z;
  CancellationTokenSource stop;
  bool listing,loading,failed,member,logged,initializing=true,updating;
  string lastInput="";
  int progress;
  int oldHeight,expandedHeight;
  int S(float n){return (int)Math.Round(z*n);}
  public int ProgressValue {
   get{return progress;}
   set{progress=Math.Max(0,Math.Min(value,1000));footer.Invalidate();}
  }
  public Studio(string dir,string appIcon){
   bin=dir;
   AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ResizeRedraw=true;
   BackColor=Art.Paper;ForeColor=Art.Ink;Icon=new Icon(appIcon);
   Text="dorodownload 3.9    ·    视频与音频下载";StartPosition=FormStartPosition.CenterScreen;
   var screen=Screen.PrimaryScreen.WorkingArea;
   using(var g=CreateGraphics())z=Math.Max(.8f,Math.Min(g.DpiX/96f,Math.Min((screen.Width-40)/780f,(screen.Height-56)/545f)));
   normal=Art.Font(14*z);Font=normal;brand=Art.Font(24*z,true);heading=Art.Font(17*z,true);
   small=Art.Font(13*z);bold=Art.Font(14*z,true);tiny=Art.Font(12*z);
   MinimumSize=SizeFromClientSize(new Size(S(758),S(545)));
   ClientSize=new Size(Math.Min(screen.Width-36,S(920)),Math.Min(screen.Height-60,S(671)));
   Controls.AddRange(new Control[]{editor,body,header,footer});
   foreach(var panel in new[]{editor,body})panel.SizeChanged+=(s,e)=>{
    if(panel.Width<1||panel.Height<1)return;
    using(var path=Art.Shape(0,0,panel.Width,panel.Height,S(13)))panel.Region=new Region(path);
   };
   header.Paint+=PaintHeader;editor.Paint+=PaintEditor;body.Paint+=PaintBody;footer.Paint+=PaintFooter;
   UrlBox=new EntryBox("粘贴视频、番剧链接或分享文字",z){AccessibleName="视频链接"};
   FolderBox=new EntryBox("选择保存位置",z){AccessibleName="保存位置"};
   editor.Controls.Add(UrlBox);
   PasteButton=Btn(editor,"粘贴","paste","flat");
   Analyze=Btn(editor,"分析视频","search","analyze");
   Formats=new FormatPicker(z);editor.Controls.Add(Formats);
   Formats.SelectedIndexChanged+=(s,e)=>body.Invalidate();
   editor.Controls.Add(FolderBox);
   Browse=Btn(editor,"","dots","flat");Browse.AccessibleName="选择保存目录";
   OpenFolder=Btn(editor,"打开目录","folder","normal");
   header.BackColor=Art.C(0xF6EEFF);Account=new AccountButton(z);header.Controls.Add(Account);
   page=Btn(body,"视频主页","link","flat");creator=Btn(body,"作者主页","profile","flat");
   copy=Btn(body,"复制标题","paste","flat");
   page.Click+=(s,e)=>Open(Info==null?"":Info.Page);
   creator.Click+=(s,e)=>Open(Info==null?"":Info.Profile);
   copy.Click+=(s,e)=>{try{if(Info!=null){Clipboard.SetText(Info.Title);Message.Text="标题已复制";}}catch{Message.Text="剪贴板正忙，请重试";}};
   All=Btn(body,"全选","","quiet");Invert=Btn(body,"反选","","quiet");None=Btn(body,"清空","","quiet");
   Chapters=new Episodes(z);body.Controls.Add(Chapters);
   Log.Multiline=true;Log.ReadOnly=true;Log.BorderStyle=BorderStyle.None;
   Log.BackColor=Art.White;Log.ForeColor=Art.Text;Log.ScrollBars=ScrollBars.Vertical;
   Log.Font=normal;Log.AccessibleName="解析详情";body.Controls.Add(Log);
   Go=Btn(footer,"开始下载","download","main");
   Go.Font=Art.Font(16*z,true);
   tips.SetToolTip(PasteButton,"从剪贴板粘贴链接并自动预览");
   tips.SetToolTip(Analyze,"重新分析，查看画质或分集信息  ·  Enter");
   tips.SetToolTip(Browse,"更换保存目录");
   tips.SetToolTip(Formats,"选择视频画质或音频格式。上下方向键可切换选项。");
   tips.SetToolTip(Account,"管理 B 站影片账号与普通投稿登录");
   Message.TextChanged+=(s,e)=>{footer.Invalidate();tips.SetToolTip(footer,Message.Text);};
   Summary.TextChanged+=(s,e)=>footer.Invalidate();
   SeriesName.TextChanged+=(s,e)=>body.Invalidate();
   Log.TextChanged+=(s,e)=>{Arrange();body.Invalidate();};
   delay.Tick+=BeginLookup;
   UrlBox.TextChanged+=(s,e)=>Schedule();
   UrlBox.KeyDown+=(s,e)=>{
    if(e.Control&&e.KeyCode==Keys.L){UrlBox.SelectAll();e.SuppressKeyPress=true;}
    if(e.Control&&e.KeyCode==Keys.V){
     try{
      string text=Clipboard.GetText();
      if(text.Contains("\n")||text.Contains("\r")){
       UrlBox.SelectedText=Regex.Replace(text.Trim(),@"[\r\n]+"," ");
       e.SuppressKeyPress=true;
      }
     }catch{Message.Text="无法读取剪贴板，请重试";}
    }
   };
   foreach(Control view in new Control[]{this,UrlBox,body,editor}){
    view.AllowDrop=true;
    view.DragEnter+=(s,e)=>{if(UrlBox.Enabled&&e.Data.GetDataPresent(DataFormats.UnicodeText))e.Effect=DragDropEffects.Copy;};
    view.DragDrop+=(s,e)=>{if(UrlBox.Enabled)UrlBox.Text=Convert.ToString(e.Data.GetData(DataFormats.UnicodeText)).Trim();};
   }
   body.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&Info!=null&&e.Y<Head()&&e.X<S(Wide()?268:190))Open(Info.Page);};
   body.MouseMove+=(s,e)=>body.Cursor=Info!=null&&e.Y<Head()&&e.X<S(Wide()?268:190)?Cursors.Hand:Cursors.Default;
   FormClosed+=(s,e)=>{delay.Stop();if(stop!=null)stop.Cancel();};
   initializing=false;Arrange();
  }
  ActionButton Btn(Control p,string t,string glyph,string style){
   var b=new ActionButton(t,glyph,style,z);p.Controls.Add(b);return b;
  }
  void Open(string url){
   if(!Lookup.PublicPage(url))return;
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch{Message.Text="无法打开网页，请检查默认浏览器。";}
  }
  public void SetAccount(bool login,bool vip,string account,string area){
   logged=login;member=vip;
   accountRegion=area??"";
   RefreshAccount();
  }
  bool biliUpload,biliUploadVip,youtubeLogin;
  string accountRegion="";
  public void SetBiliUpload(bool login,bool vip){biliUpload=login;biliUploadVip=vip;RefreshAccount();}
  public void SetYoutubeLogin(bool login){youtubeLogin=login;RefreshAccount();}
  void RefreshAccount(){
   string bili=logged||biliUpload?(logged&&member||biliUpload&&biliUploadVip?"B 站大会员":"B 站"):"";
   Account.SetSessions(bili,youtubeLogin);
   string hint=bili==""?"B 站未登录":logged?"B 站影片已登录":"B 站普通投稿已登录";
   if(logged&&accountRegion!="")hint+=" · "+accountRegion;
   tips.SetToolTip(Account,hint+"\n"+(youtubeLogin?"YouTube 已读取登录会话":"YouTube 未登录或待验证"));
   Arrange();
   header.Invalidate();
  }
  public void StopLookup(){
   delay.Stop();if(stop!=null){stop.Cancel();stop=null;}
   loading=false;body.Invalidate();
  }
  public string NormalizedLink(){return Lookup.Parse(UrlBox.Text);}
  public void Schedule(){
   if(!AutoPreview)return;
   StopLookup();lastInput=UrlBox.Text;
   if(Info!=null){Info.DisposeImage();Info=null;}
   failed=false;tips.SetToolTip(body,"");
   if(!String.IsNullOrWhiteSpace(lastInput)){loading=true;delay.Start();}
   Arrange();body.Invalidate();
  }
  public void Fallback(string title,string author,string time,string url,string platform){
   if(Info!=null||String.IsNullOrWhiteSpace(title)||!Lookup.PublicPage(url))return;
   Info=new Preview{Title=title,Author=author,Duration=time,Page=url,Platform=platform};
   failed=false;loading=false;Arrange();body.Invalidate();
  }
  async void BeginLookup(object source,EventArgs args){
   delay.Stop();
   if(IsDisposed||Disposing)return;
   string url=NormalizedLink();
   if(url==""){loading=false;failed=true;if(UrlBox.Enabled)Message.Text="解析失败    ·    请粘贴 B 站、YouTube 或 X 视频链接";body.Invalidate();return;}
   var own=new CancellationTokenSource();stop=own;var token=own.Token;
   var lookup=new Lookup(bin,logged,member,token);
   try{
    Preview p=null;
    try{p=await Task.Run(()=>lookup.Read(url),token);}catch(Exception){}
    if(token.IsCancellationRequested||IsDisposed||Disposing)return;
    loading=false;
    if(p==null){
     failed=Info==null;
     if(failed&&UrlBox.Enabled&&!listing&&Log.TextLength==0&&Message.Text.StartsWith("按 Enter"))
      Message.Text="自动解析失败    ·    点击「分析视频」重试";
     body.Invalidate();return;
    }
    Info=p;failed=false;
    tips.SetToolTip(page,p.Page);tips.SetToolTip(creator,p.Profile);
    tips.SetToolTip(body,p.Title);Arrange();body.Invalidate();
    if(PreviewReady!=null)PreviewReady(this,EventArgs.Empty);
    Bitmap img=null;
    try{img=await Task.Run(()=>lookup.Cover(p),token);}catch(Exception){}
    if(img!=null){
     if(token.IsCancellationRequested||IsDisposed||Info!=p){img.Dispose();return;}
     p.Poster=img;body.Invalidate();
    }
   }finally{if(stop==own)stop=null;own.Dispose();}
  }
  public void SetList(bool on){
   if(!listing&&on){oldHeight=ClientSize.Height;expandedHeight=0;}
   MinimumSize=SizeFromClientSize(new Size(S(758),Math.Min(Screen.FromControl(this).WorkingArea.Height-60,S(on?660:545))));
   if(listing!=on&&on&&WindowState==FormWindowState.Normal){
    var area=Screen.FromControl(this).WorkingArea;
    int ideal=Math.Min(area.Height-60,S(475+Math.Min(12,Chapters.Items.Count)*38));
    if(ClientSize.Height<ideal){
     int delta=ideal-ClientSize.Height;Top=Math.Max(area.Top+4,Math.Min(Top-delta/2,area.Bottom-Height-delta-8));
     ClientSize=new Size(ClientSize.Width,ideal);expandedHeight=ClientSize.Height;
    }
   }
   if(listing&&!on&&WindowState==FormWindowState.Normal&&ClientSize.Height==expandedHeight&&oldHeight>0){
    int delta=ClientSize.Height-oldHeight;
    ClientSize=new Size(ClientSize.Width,oldHeight);Top+=delta/2;
   }
   listing=on;Arrange();body.Invalidate();footer.Invalidate();
  }
  bool Wide(){return !listing&&body.Height>=S(226)&&Log.TextLength==0;}
  int Head(){return Info!=null?(Wide()?S(170):S(126)):S(58);}
  protected override void OnResize(EventArgs args){base.OnResize(args);Arrange();}
  void Arrange(){
   if(initializing||updating||WindowState==FormWindowState.Minimized||ClientSize.Width<S(600))return;
   updating=true;
   try{
    int w=ClientSize.Width,h=ClientSize.Height,pad=S(24),head=S(72),foot=S(102),y=head+S(20);
    header.SetBounds(0,0,w,head);
    int accountWidth=Account.DesiredWidth;
    Account.SetBounds(w-pad-accountWidth,S(16),accountWidth,S(40));
    int formW=w-2*pad;
    editor.SetBounds(pad+S(1),y+S(1),formW-S(2),S(171));
    int right=editor.Width-S(20),action=right-S(138),end=action-S(14);
    UrlBox.SetBounds(S(62),S(26)-UrlBox.PreferredHeight/2+S(15),end-S(157),UrlBox.PreferredHeight);
    PasteButton.SetBounds(end-S(84),S(24),S(79),S(34));
    Analyze.SetBounds(action,S(18),S(138),S(46));
    Formats.SetBounds(S(19),S(108),S(233),S(44));
    FolderBox.SetBounds(S(310),S(130)-FolderBox.PreferredHeight/2,end-S(358),FolderBox.PreferredHeight);
    Browse.SetBounds(end-S(41),S(113),S(36),S(34));
    OpenFolder.SetBounds(action,S(108),S(138),S(44));
    footer.SetBounds(0,h-foot,w,foot);
    Go.SetBounds(w-pad-S(180),(foot-S(52))/2,S(180),S(52));
    int top=y+S(190);
    body.SetBounds(pad+S(1),top+S(1),formW-S(2),Math.Max(S(130),h-foot-top-S(20)));
    int m=Head(),b=body.Width;
    int sx=S(Wide()?280:202),by=S(Wide()?113:78);
    page.SetBounds(sx,by,S(103),S(32));creator.SetBounds(sx+S(106),by,S(106),S(32));
    copy.SetBounds(sx+(Info!=null&&Info.Profile!=""?S(215):S(106)),by,S(104),S(32));
    page.Visible=copy.Visible=Info!=null;creator.Visible=Info!=null&&Info.Profile!="";
    All.Visible=Invert.Visible=None.Visible=Chapters.Visible=listing;
    int toolbar=Info==null?0:m;
    All.SetBounds(b-S(202),toolbar+S(7),S(59),S(33));
    Invert.SetBounds(b-S(140),toolbar+S(7),S(59),S(33));
    None.SetBounds(b-S(78),toolbar+S(7),S(59),S(33));
    int listY=toolbar+S(47);
    Chapters.SetBounds(S(15),listY,b-S(30),Math.Max(S(25),body.Height-listY-S(12)));
    int textY=Info!=null?m+S(14):m;
    Log.SetBounds(S(22),textY,b-S(44),Math.Max(0,body.Height-textY-S(14)));
    Log.Visible=!listing&&!String.IsNullOrWhiteSpace(Log.Text);
   }finally{updating=false;}
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);if(initializing)return;
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   foreach(var p in new[]{editor,body}){
    var r=p.Bounds;
    Art.Box(g,Art.C(0xF0E6F4),r.X-1,r.Y+2,r.Width+2,r.Height+2,S(15));
    Art.Box(g,Art.White,r.X-1,r.Y-1,r.Width+2,r.Height+2,S(14),Art.C(0xEADFF0));
   }
  }
  void PaintHeader(object sender,PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=header.Width;
   Art.Grad(g,Art.C(0xFFE4F2),Art.C(0xF5EDFF),0,0,w,header.Height,0);
   Art.Mark(g,S(25),S(16),S(40));
   int space=Account.Left-S(533);
   if(space>S(56)){
    int star=S(533)+space/2;
    Art.Sparkle(g,star,S(31),S(10),Art.C(0xE4C6F4));
    Art.Sparkle(g,star+S(19),S(45),S(5),Art.C(0xF1B8DA));
   }
   Art.Type(g,"dorodownload",brand,Art.Ink,new Rectangle(S(77),0,S(193),header.Height));
   Art.Box(g,Art.Sky,S(264),S(24),S(42),S(24),S(7));Art.Center(g,"3.9",tiny,Art.Deep,S(264),S(24),S(42),S(24));
   Art.Line(g,Art.Edge,S(320),S(26),S(320),S(46));
   Art.Type(g,"哔哩哔哩    /    YouTube    /    X",small,Art.Sub,new Rectangle(S(335),0,S(236),header.Height));
   Art.Line(g,Art.Edge,0,header.Height-1,w,header.Height-1);
  }
  void PaintEditor(object sender,PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int end=Analyze.Left-S(14);
   BoxInput(g,UrlBox,20,19,end,44,"link");
   Art.Line(g,Art.Edge,end-S(89),S(30),end-S(89),S(52));
   Art.Type(g,"下载格式",bold,Art.Text,new Rectangle(S(22),S(77),S(150),S(25)));
   Art.Type(g,"保存位置",bold,Art.Text,new Rectangle(S(272),S(77),S(150),S(25)));
   BoxInput(g,FolderBox,270,109,end,42,"folder");
  }
  void BoxInput(Graphics g,Control c,int x,int y,int end,int h,string icon){
   var border=c.Focused?Art.Blue:Art.Edge;
   Art.Box(g,Art.White,S(x),S(y),end-S(x),S(h),S(9),border,c.Focused?1.4f*z:z);
   Art.Icon(g,icon,c.Focused?Art.Blue:Art.Sub,S(x+14),S(y+(h-20)/2),S(20));
  }
  string AudioHint(){
   int rate=Formats.SelectedIndex==8?96:192;
   TimeSpan span;string duration=Info.Duration??"";
   if(Regex.IsMatch(duration,@"^\d{1,2}:\d{2}$"))duration="00:"+duration;
   if(TimeSpan.TryParse(duration,out span)&&span.TotalSeconds>0){
    double mb=span.TotalSeconds*rate/8000.0;
    return "MP3  "+rate+" kbps    ·    预计成品约 "+mb.ToString("0.0")+" MB    ·    进度按源文件大小计算";
   }
   return "MP3  "+rate+" kbps    ·    每小时约 "+(rate==96?"43":"86")+" MB";
  }
  void PaintBody(object sender,PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=body.Width,h=body.Height;
   if(Info!=null){
    bool wide=Wide();
    var r=new Rectangle(S(20),S(17),S(wide?242:164),S(wide?136:92));var p=Info;
    Art.Box(g,Art.Sky,r.X,r.Y,r.Width,r.Height,S(10));
    if(p.Poster!=null){
     var old=g.Save();
     using(var path=Art.Shape(r.X,r.Y,r.Width,r.Height,S(10)))g.SetClip(path);
     float scale=Math.Max((float)r.Width/p.Poster.Width,(float)r.Height/p.Poster.Height);
     float tw=scale*p.Poster.Width,th=scale*p.Poster.Height;
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(p.Poster,r.X+(r.Width-tw)/2,r.Y+(r.Height-th)/2,tw,th);g.Restore(old);
    }else Art.Icon(g,"video",Art.Blue,r.X+r.Width/2-S(17),r.Y+r.Height/2-S(17),S(34));
   if(!String.IsNullOrWhiteSpace(p.Duration)&&p.Duration!="-"){
     int dw=Art.Len(p.Duration,tiny)+S(12);
     Art.Box(g,Color.FromArgb(184,13,23,48),r.Right-dw-S(6),r.Bottom-S(26),dw,S(20),S(4));
     Art.Center(g,p.Duration,tiny,Art.White,r.Right-dw-S(6),r.Bottom-S(26),dw,S(20));
    }
    int left=S(wide?285:207);
    int available=w-left-S(20);
    bool wrap=wide&&Art.Len(p.Title,heading)>available;
    if(wrap)TextRenderer.DrawText(g,p.Title,heading,new Rectangle(left,S(14),available,S(52)),Art.Ink,TextFormatFlags.NoPadding|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    else Art.Type(g,p.Title,heading,Art.Ink,new Rectangle(left,S(wide?21:15),available,S(29)));
    string meta=String.Join("    ·    ",new[]{p.Platform,p.Author,p.Title.Contains(p.Detail)?"":p.Detail}.Where(t=>!String.IsNullOrEmpty(t)));
    if(wrap&&p.Facts!="")meta+="    ·    "+p.Facts;
    Art.Type(g,meta,small,Art.Sub,new Rectangle(left,S(wrap?70:wide?53:45),available,S(27)));
    if(wide&&!wrap)Art.Type(g,p.Facts,small,Art.Sub,new Rectangle(left,S(79),available,S(26)));
    Art.Line(g,Art.Edge,S(21),Head()-1,w-S(21),Head()-1);
    if(!listing&&String.IsNullOrWhiteSpace(Log.Text)){
     if(h>=Head()+S(35)){
      string hint=Formats.SelectedIndex==8||Formats.SelectedIndex==4?AudioHint():
       Formats.SelectedIndex==6?"WAV 为未压缩音频，每小时约 635–691 MB。":"点击「分析视频」可查看可用画质和下载详情。";
      Art.Type(g,hint,normal,Art.Sub,new Rectangle(S(22),Head()+Math.Min(S(18),(h-Head()-S(30))/2),w-S(44),S(30)));
     }
    }
   }
   if(listing||Info==null){
    int top=listing&&Info!=null?Head():0;
    string caption=listing?(Info!=null?"正片选集    ·    "+Chapters.Items.Count+" 集":SeriesName.Text):"视频信息";
    Art.Icon(g,listing?"list":"video",Art.Blue,S(20),top+S(15),S(20));
    Art.Type(g,caption,bold,Art.Ink,new Rectangle(S(49),top+S(4),w-S(270),S(41)));
    if(!listing&&String.IsNullOrWhiteSpace(Log.Text)){
     bool compact=h<S(219);
     int mid=(h+S(35))/2,cy=mid+(compact?-S(12):S(33));
     if(!compact)Art.Illustration(g,w/2,mid-S(38),z);
     string line=loading?"正在读取视频信息…":failed?"暂时无法预览":"等待添加视频";
     string sub=loading?"正在获取标题、作者和封面":failed?"请检查链接，或点击「分析视频」重试":"粘贴或拖入链接即可自动预览，番剧支持批量选集";
     Art.Center(g,line,heading,Art.Ink,S(20),cy-S(12),w-S(40),S(26));
     Art.Center(g,sub,small,Art.Sub,S(20),cy+S(17),w-S(40),S(23));
    }
   }
  }
  void PaintFooter(object sender,PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=footer.Width,limit=Go.Left-S(26),left=S(26);
   Art.Line(g,Art.Edge,0,0,w,0);
   string txt=Message.Text;
   bool fail=Regex.IsMatch(txt,"失败|中断|无法|无效|错误");
   Color accent=fail?Art.C(0xB35221):progress>=1000?Art.Mint:Art.Blue;
   txt=Regex.Replace(txt,@"\s*·\s*\d+(?:\.\d+)?%\s*"," ");
   Art.Dot(g,accent,left+S(4),S(25),S(4));
   Art.Type(g,txt,normal,fail?accent:Art.Ink,new Rectangle(left+S(16),S(7),limit-left-S(89),S(35)));
   string pct=(progress/10.0).ToString("0.#")+"%";
   Art.Type(g,pct,bold,accent,new Rectangle(limit-S(72),S(7),S(72),S(35)),TextFormatFlags.Right);
   Art.Box(g,Art.C(0xE7ECF6),left,S(47),limit-left,S(7),S(4));
   float n=(limit-left)*progress/1000f;
   if(n>=1)Art.Grad(g,Art.Blue,Art.C(0xD66BAA),left,S(47),n,S(7),S(4));
   string sub=listing?Summary.Text:"单个任务    ·    暂停后可继续下载";
   if(!listing&&UrlBox.TextLength==0)sub="按 Ctrl + V 粘贴链接    ·    Enter 分析视频";
   Art.Type(g,sub,small,Art.Sub,new Rectangle(left,S(61),limit-left,S(28)));
  }
  protected override void Dispose(bool disposing){
   if(disposing){delay.Dispose();tips.Dispose();if(Info!=null)Info.DisposeImage();Message.Dispose();Summary.Dispose();SeriesName.Dispose();}
   base.Dispose(disposing);
  }
 }
}









