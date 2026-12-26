using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Shiying.UI {
 public class ActionButton : Button {
  public string Glyph,Kind;
  protected bool hot,down;
  protected readonly float z;
  public ActionButton(string text,string glyph,string kind,float scale){
   z=scale;Text=text;Glyph=glyph;Kind=kind;
   Font=Art.Font((kind=="quiet"?13:14)*z,kind=="main"||kind=="analyze");
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   UseVisualStyleBackColor=false;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
   BackColor=Art.White;Cursor=Cursors.Hand;UseMnemonic=false;
  }
  protected int S(float n){return (int)Math.Round(n*z);}
  protected override void OnMouseEnter(EventArgs e){hot=true;base.OnMouseEnter(e);Invalidate();}
  protected override void OnMouseLeave(EventArgs e){down=hot=false;base.OnMouseLeave(e);Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){down=true;base.OnMouseDown(e);Invalidate();}
  protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);Invalidate();}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   g.Clear(Parent==null?Art.White:Parent.BackColor);
   bool main=Kind=="main",analyze=Kind=="analyze",choice=Kind=="choice",auth=Kind=="auth";
   Color bg=Art.White,fg=Art.Text,edge=Art.Edge;
   if(main){bg=Art.Blue;fg=Art.White;edge=bg;}
   if(analyze){bg=Art.Sky;fg=Art.Deep;edge=Art.C(0xE8D6F6);}
   if(Kind=="flat"||Kind=="quiet"){edge=bg;fg=Kind=="quiet"?Art.Sub:Art.Blue;}
   if(!Enabled){bg=main?Art.C(0xE1E8F6):Art.White;fg=main?Art.Sub:Art.Light;edge=main?bg:Art.C(0xECF0F8);}
   else if(down||hot||Focused&&ShowFocusCues){
    bg=main?Art.Deep:(down?Art.C(0xDBE5FF):Art.Sky);
    edge=main?bg:Art.C(0xDABAEA);
    fg=main?Art.White:Art.Blue;
   }
   if(main&&Enabled&&!hot&&!down)Art.Grad(g,Art.C(0xB44CA6),Art.C(0x7945BD),1,1,Width-2,Height-2,10*z);
   else Art.Box(g,bg,1,1,Width-2,Height-2,9*z,edge,z);
   string icon=main&&Text.StartsWith("暂停")?"pause":Glyph;
   if(main&&Text.Contains("登录"))icon="profile";
   if(main&&Text=="打开目录")icon="folder";
   if(main&&Text.StartsWith("取消"))icon=""; 
   if(choice)icon=Text.StartsWith("MP4")?"video":"audio";
   int iw=S(main?20:18),gap=icon==""?0:iw+S(7),arrow=auth?S(20):0;
   int textSize=Art.Len(Text,Font);
   int left=choice?S(14):Math.Max(S(4),(Width-gap-textSize-arrow)/2);
   if(icon!="")Art.Icon(g,icon,choice&&Enabled?Art.Blue:fg,left,(Height-iw)/2f,iw);
   Art.Type(g,Text,Font,fg,new Rectangle(left+gap,0,Math.Max(1,Width-left-gap-(choice?S(35):arrow+S(3))),Height));
   if(choice||auth)Art.Icon(g,"chev",Enabled?Art.Sub:Art.Light,choice?Width-S(29):Width-left-S(14),(Height-S(15))/2f,S(15));
   if(Focused&&ShowFocusCues)using(var path=Art.Shape(4,4,Width-8,Height-8,6*z))using(var p=new Pen(fg,1)){p.DashStyle=DashStyle.Dot;g.DrawPath(p,path);}
  }
 }
 public sealed class AccountButton : ActionButton {
  string bili="";
  bool youtube;
  public AccountButton(float scale):base("账号","profile","auth",scale){}
  public int DesiredWidth {
   get{return bili==""&&!youtube?S(104):S(35)+(bili==""?0:S(29)+Art.Len(bili,Font))+(youtube?S(29)+Art.Len("YouTube",Font):0);}
  }
  public void SetSessions(string biliLabel,bool youtubeActive){
   bili=biliLabel;youtube=youtubeActive;
   AccessibleName=String.Join("，",new[]{
    "账号",bili==""?"B 站未登录":bili+"已登录",youtube?"YouTube 已登录":"YouTube 未登录"});
   Invalidate();
  }
  int DrawSession(Graphics g,int left,string name){
   int width=Art.Len(name,Font)+S(27);
   int y=(Height-S(27))/2;
   Art.Box(g,Art.C(0xEAF7F2),left,y,width,S(27),S(7));
   Art.Dot(g,Art.Mint,left+S(10),Height/2f,S(3));
   Art.Type(g,name,Font,Art.C(0x195C49),new Rectangle(left+S(19),y,width-S(22),S(27)));
   return left+width+S(3);
  }
  protected override void OnPaint(PaintEventArgs e){
   if(bili==""&&!youtube){base.OnPaint(e);return;}
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.Clear(Parent.BackColor);
   bool focus=Focused&&ShowFocusCues;
   Art.Box(g,hot||down?Art.C(0xF5F8FC):Art.White,1,1,Width-2,Height-2,S(10),focus?Art.Blue:Art.Edge,z);
   int left=S(8);
   if(bili!="")left=DrawSession(g,left,bili);
   if(youtube)DrawSession(g,left,"YouTube");
   Art.Icon(g,"chev",Enabled?Art.Sub:Art.Light,Width-S(21),(Height-S(13))/2f,S(13));
  }
 }
 public sealed class FormatPicker : ActionButton {
  readonly string[] names={"MP4  ·  自动选择","MP4  ·  最高 1080p","MP4  ·  最高 720p","MP4  ·  最高 360p","MP3  ·  192 kbps","M4A  ·  音频","WAV  ·  未压缩","MP4  ·  最高 480p","MP3  ·  96 kbps  小体积"};
  readonly int[] order={0,1,2,7,3,8,4,5,6};
  readonly ContextMenuStrip options=new ContextMenuStrip();
  readonly ToolStripMenuItem[] entries=new ToolStripMenuItem[9];
  int selected=-1;
  public event EventHandler SelectedIndexChanged;
  public int SelectedIndex{
   get{return selected;}
   set{
    if(value<0||value>=names.Length||selected==value)return;
    selected=value;Text=names[value];AccessibleName="下载格式 "+Text;
    for(int i=0;i<entries.Length;i++)entries[i].Checked=(i==value);
    Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
   }
  }
  public FormatPicker(float z):base("","video","choice",z){
   options.Font=Font;options.ShowCheckMargin=true;options.ShowImageMargin=false;
   foreach(int id in order){
    int index=id;
    if(index==8)options.Items.Add(new ToolStripSeparator());
    var entry=new ToolStripMenuItem(names[index]);entry.AutoSize=false;entry.Height=S(31);entry.Width=S(235);
    entry.Click+=(s,e)=>SelectedIndex=index;
    entries[index]=entry;options.Items.Add(entry);
   }
   SelectedIndex=0;
  }
  protected override void OnClick(EventArgs e){
   base.OnClick(e);options.MinimumSize=new Size(Width,0);options.Show(this,0,Height);
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys keys){
   if(keys==Keys.Down||keys==Keys.Up){
    int curr=Array.IndexOf(order,selected)+(keys==Keys.Down?1:-1);
    SelectedIndex=order[Math.Max(0,Math.Min(order.Length-1,curr))];return true;
   }
   if(keys==Keys.F4||keys==(Keys.Alt|Keys.Down)){OnClick(EventArgs.Empty);return true;}
   return base.ProcessCmdKey(ref msg,keys);
  }
  protected override void Dispose(bool disposing){if(disposing)options.Dispose();base.Dispose(disposing);}
 }
 public sealed class EntryBox:TextBox {
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr w,string text);
  readonly string cue;
  public EntryBox(string placeholder,float scale){
   cue=placeholder;Font=Art.Font(14*scale);BorderStyle=BorderStyle.None;BackColor=Color.White;ForeColor=Art.Ink;
   ShortcutsEnabled=true;
  }
  protected override void OnHandleCreated(EventArgs e){
   base.OnHandleCreated(e);SendMessage(Handle,0x1501,(IntPtr)1,cue);
  }
  protected override void OnEnter(EventArgs e){base.OnEnter(e);if(Parent!=null)Parent.Invalidate();}
  protected override void OnLeave(EventArgs e){base.OnLeave(e);if(Parent!=null)Parent.Invalidate();}
 }
 public class Episodes:ListView {
  readonly float z;
  readonly Font caption,badge;
  readonly ImageList rows;
  int S(float n){return (int)Math.Round(z*n);}
  public Episodes(float scale){
   z=scale;Font=Art.Font(14*z);caption=Art.Font(13*z,true);badge=Art.Font(12.5f*z);
   View=View.Details;HeaderStyle=ColumnHeaderStyle.Nonclickable;MultiSelect=false;
   DoubleBuffered=true;BorderStyle=BorderStyle.None;CheckBoxes=true;ShowItemToolTips=true;FullRowSelect=true;
   AccessibleName="剧集列表";BackColor=Art.White;OwnerDraw=true;HideSelection=true;
   rows=new ImageList();rows.ImageSize=new Size(1,S(38));SmallImageList=rows;
   Columns.Add("集数",S(110));Columns.Add("标题",S(220));Columns.Add("时长",S(116));Columns.Add("下载状态",S(120));
   ItemChecked+=(s,e)=>Invalidate();
  }
  protected override void OnSizeChanged(EventArgs e){
   base.OnSizeChanged(e);
   if(Columns.Count==4)Columns[1].Width=Math.Max(S(100),ClientSize.Width-S(346)-SystemInformation.VerticalScrollBarWidth-2);
  }
  protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e){
   var r=e.Bounds;var g=e.Graphics;
   using(var b=new SolidBrush(Art.C(0xF4F7FC)))g.FillRectangle(b,r);
   r.X+=e.ColumnIndex==0?S(43):S(10);
   Art.Type(g,e.Header.Text,caption,Art.Sub,r);
  }
  protected override void OnDrawItem(DrawListViewItemEventArgs e){}
  protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){
   var g=e.Graphics;var r=e.Bounds;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   bool sel=e.Item.Checked,focus=Focused&&e.Item.Selected;
   using(var b=new SolidBrush(focus?Art.C(0xE7EEFF):sel?Art.C(0xF3F7FF):Art.White))g.FillRectangle(b,r);
   Art.Line(g,Art.C(0xEFF2F7),r.Left,r.Bottom-1,r.Right,r.Bottom-1);
   int mid=r.Y+r.Height/2;
   if(e.ColumnIndex==0){
    int a=S(16),x=S(12);
    Art.Box(g,sel?Art.Blue:Art.White,x,mid-a/2,a,a,S(4),sel?Art.Blue:Art.C(0xB8C6DB),1.2f*z);
    if(sel)Art.Icon(g,"check",Art.White,x,mid-a/2,a);
    r.X+=S(43);r.Width-=S(45);
   }else if(e.ColumnIndex==3){
    string txt=e.SubItem.Text;
    bool bad=txt.Contains("失败")||txt.Contains("暂停")||txt.StartsWith("需");
    bool ready=txt.Contains("完成")||txt.Contains("成功");
    bool busy=txt.Contains("下载")||txt.Contains("处理");
    var bg=bad?Art.C(0xFFF1E6):ready?Art.C(0xE2F6F0):busy?Art.C(0xE6EDFF):Art.C(0xE9EDF5);
    var fg=bad?Art.C(0xA84717):ready?Art.Mint:busy?Art.Blue:Art.Sub;
    int w=Math.Min(r.Width-S(2),Math.Max(S(76),Art.Len(txt,badge)+S(23)));
    Art.Box(g,bg,r.Left,mid-S(12),w,S(24),S(12));Art.Center(g,txt,badge,fg,r.Left,mid-S(12),w,S(24));return;
   }else{r.X+=S(10);r.Width-=S(18);}
   Art.Type(g,e.SubItem.Text,Font,e.ColumnIndex==2?Art.Sub:Art.Text,r);
  }
  protected override void WndProc(ref Message m){
   if((m.Msg==0x201||m.Msg==0x203)&&Enabled&&CheckBoxes){
    int xy=(int)m.LParam;var row=GetItemAt((short)xy,(short)(xy>>16));
    if(row!=null){
     if(m.Msg==0x201){Focus();row.Selected=true;row.Focused=true;row.Checked=!row.Checked;}
     m.Result=IntPtr.Zero;return;
    }
   }
   base.WndProc(ref m);
  }
  protected override void Dispose(bool disposing){if(disposing){caption.Dispose();badge.Dispose();rows.Dispose();}base.Dispose(disposing);}
 }
}
