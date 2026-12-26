using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Shiying.UI {
 internal static class Art {
  internal static readonly Color Ink=C(0x302246), Text=C(0x4A3A5C), Sub=C(0x71617F),
   Light=C(0x9E8EAB), Edge=C(0xE9DFF1), Paper=C(0xFAF5FC), Sky=C(0xF5ECFC),
   Blue=C(0x7949B9), Deep=C(0x613396), Mint=C(0x008679), White=Color.White;
  internal static Color C(int n){return Color.FromArgb(255,(n>>16)&255,(n>>8)&255,n&255);}
  public static Font Font(float px,bool strong=false){return new Font("Microsoft YaHei UI",px,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
  public static int Len(string t,Font f){return TextRenderer.MeasureText(t,f,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width;}
  public static void Type(Graphics g,string t,Font f,Color c,Rectangle r,TextFormatFlags align=TextFormatFlags.Left){
   TextRenderer.DrawText(g,t,f,r,c,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|align);
  }
  public static void Center(Graphics g,string t,Font f,Color c,int x,int y,int w,int h){Type(g,t,f,c,new Rectangle(x,y,w,h),TextFormatFlags.HorizontalCenter);}
  public static GraphicsPath Shape(float x,float y,float w,float h,float radius){
   var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(w,h));
   if(d<1){p.AddRectangle(new RectangleF(x,y,w,h));return p;}
   p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
   p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
  }
  public static void Box(Graphics g,Color fill,float x,float y,float w,float h,float r,Color? stroke=null,float pen=1){
   if(w<=0||h<=0)return;
   using(var path=Shape(x,y,w,h,r)){
    using(var b=new SolidBrush(fill))g.FillPath(b,path);
    if(stroke.HasValue)using(var p=new Pen(stroke.Value,pen))g.DrawPath(p,path);
   }
  }
  public static void Grad(Graphics g,Color a,Color b,float x,float y,float w,float h,float r){
   using(var path=Shape(x,y,w,h,r))
   using(var brush=new LinearGradientBrush(new RectangleF(x,y,w,h),a,b,24f))g.FillPath(brush,path);
  }
  public static void Line(Graphics g,Color color,float x,float y,float x2,float y2,float width=1){
   using(var p=new Pen(color,width)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,y,x2,y2);}
  }
  public static void Dot(Graphics g,Color c,float x,float y,float radius){
   using(var b=new SolidBrush(c))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
  }
  public static void Mark(Graphics g,float x,float y,float size){
   var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/48,size/48);
   Grad(g,C(0xAA79EF),C(0x8050C2),0,0,48,48,13);
   using(var path=new GraphicsPath()){
    path.AddLine(16,10,35,21);path.AddBezier(35,21,38,23,38,25,35,27);path.AddLine(35,27,16,38);
    path.AddBezier(16,38,13,40,11,38,11,35);path.AddLine(11,35,11,13);
    path.AddBezier(11,13,11,10,13,8,16,10);g.FillPath(Brushes.White,path);
   }
   using(var p=new Pen(C(0xFFD1E8),5)){
    p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
    g.DrawLines(p,new Point[]{new Point(24,33),new Point(30,39),new Point(40,29)});
   }
   g.Restore(state);
  }
  public static void Icon(Graphics g,string key,Color c,float x,float y,float side){
   if(String.IsNullOrEmpty(key))return;
   var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TranslateTransform(x,y);g.ScaleTransform(side/24,side/24);
   using(var pen=new Pen(c,1.85f)){
    pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
    switch(key){
     case "link":
      g.DrawArc(pen,2,11,11,11,45,180);g.DrawArc(pen,11,2,11,11,225,180);
      g.DrawLine(pen,3.6f,12.6f,7,9.2f);g.DrawLine(pen,11.4f,20.4f,14.8f,17);
      g.DrawLine(pen,9.2f,7,12.6f,3.6f);g.DrawLine(pen,17,14.8f,20.4f,11.4f);
      g.DrawLine(pen,8.3f,15.7f,15.7f,8.3f);break;
     case "folder":
      using(var path=new GraphicsPath()){
       path.AddLines(new Point[]{new Point(2,8),new Point(2,5),new Point(9,5),new Point(12,8),new Point(22,8),new Point(22,20),new Point(2,20),new Point(2,8)});
       g.DrawPath(pen,path);
      }
      g.DrawLine(pen,2,10,22,10);break;
     case "paste":
      using(var p=Shape(5,5,14,17,2))g.DrawPath(pen,p);
      Box(g,White,9,2,6,5,1.6f,c,1.7f);g.DrawLine(pen,9,12,15,12);g.DrawLine(pen,9,16,13,16);break;
     case "search":
      g.DrawEllipse(pen,3,3,14,14);g.DrawLine(pen,15.5f,15.5f,21,21);break;
     case "list":
      for(int i=0;i<3;i++){Dot(g,c,4,5+i*7,1.55f);g.DrawLine(pen,9,5+i*7,21,5+i*7);}break;
     case "profile":
      g.DrawEllipse(pen,8,3,8,8);g.DrawArc(pen,4,14,16,12,180,180);break;
     case "chev":
      g.DrawLines(pen,new Point[]{new Point(6,9),new Point(12,15),new Point(18,9)});break;
     case "audio":
      g.DrawEllipse(pen,2,15,7,6);g.DrawEllipse(pen,14,12,7,6);
      g.DrawLines(pen,new Point[]{new Point(9,18),new Point(9,6),new Point(21,3),new Point(21,15)});break;
     case "video":
      using(var p=Shape(2,4,20,16,3))g.DrawPath(pen,p);
      using(var b=new SolidBrush(c))g.FillPolygon(b,new Point[]{new Point(10,8),new Point(16,12),new Point(10,16)});break;
     case "pause":
      Box(g,c,5,4,5,16,1.5f);Box(g,c,14,4,5,16,1.5f);break;
     case "download":
      g.DrawLine(pen,12,3,12,15);g.DrawLines(pen,new Point[]{new Point(7,10),new Point(12,15),new Point(17,10)});
      g.DrawLines(pen,new Point[]{new Point(3,15),new Point(3,20),new Point(21,20),new Point(21,15)});break;
     case "check":
      g.DrawLines(pen,new Point[]{new Point(5,12),new Point(10,17),new Point(19,7)});break;
     case "dots":
      Dot(g,c,5,12,1.6f);Dot(g,c,12,12,1.6f);Dot(g,c,19,12,1.6f);break;
    }
   }
   g.Restore(state);
  }
  public static void Sparkle(Graphics g,float x,float y,float size,Color color){
   using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{
    new PointF(x,y-size),new PointF(x+size*.23f,y-size*.23f),new PointF(x+size,y),
    new PointF(x+size*.23f,y+size*.23f),new PointF(x,y+size),new PointF(x-size*.23f,y+size*.23f),
    new PointF(x-size,y),new PointF(x-size*.23f,y-size*.23f)});
  }
  static void Heart(Graphics g,float x,float y,float size,Color color){
   var state=g.Save();
   g.TranslateTransform(x,y);g.ScaleTransform(size,size);
   using(var path=new GraphicsPath()){
    path.AddBezier(0,.48f,-1,-.14f,-.43f,-.78f,0,-.33f);
    path.AddBezier(0,-.33f,.43f,-.78f,1,-.14f,0,.48f);
    path.CloseFigure();
    using(var brush=new SolidBrush(color))g.FillPath(brush,path);
   }
   g.Restore(state);
  }
  public static void Illustration(Graphics g,float cx,float cy,float z){
   var state=g.Save();g.TranslateTransform(cx,cy);g.ScaleTransform(z,z);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var b=new SolidBrush(C(0xF9ECFA)))g.FillEllipse(b,-86,31,172,12);
   using(var p=new Pen(C(0xEAD6F2),1.1f)){p.DashPattern=new float[]{3,4};g.DrawEllipse(p,-114,-26,228,57);}
   Sparkle(g,-88,-11,11,C(0xE5B2E9));Sparkle(g,91,2,13,C(0xDAADF9));
   Heart(g,69,-25,19,C(0xE76DA5));Heart(g,-67,17,10,C(0xF199C3));
   var a=g.Save();g.TranslateTransform(53,15);g.RotateTransform(14);
   Grad(g,C(0xFFD8EB),C(0xF5B6DA),-18,-16,36,32,8);
   Icon(g,"audio",C(0xA04B80),-11,-11,22);g.Restore(a);
   using(var ears=new GraphicsPath()){
    ears.AddBezier(-45,-9,-51,-46,-42,-45,-21,-21);
    ears.AddLine(-21,-21,21,-21);
    ears.AddBezier(21,-21,42,-45,51,-46,45,-9);
    ears.CloseFigure();
    using(var b=new SolidBrush(C(0xB58BE9)))g.FillPath(b,ears);
   }
   g.FillPolygon(Brushes.MistyRose,new[]{new Point(-41,-32),new Point(-38,-14),new Point(-27,-19)});
   g.FillPolygon(Brushes.MistyRose,new[]{new Point(41,-32),new Point(38,-14),new Point(27,-19)});
   Grad(g,C(0xD9B5FF),C(0xA57CDB),-48,-24,96,62,21);
   Box(g,C(0xFFF9FF),-39,-15,78,43,16);
   Dot(g,C(0x65428B),-16,3,6);Dot(g,White,-18,0,1.9f);
   using(var wink=new Pen(C(0x65428B),2.4f)){
    wink.StartCap=wink.EndCap=LineCap.Round;
    g.DrawBezier(wink,10,4,13,-2,19,-2,23,4);
   }
   Box(g,C(0xF9A8CB),-33,9,15,7,4);Box(g,C(0xF9A8CB),18,9,15,7,4);
   for(int i=0;i<3;i++){
    Line(g,C(0xE477A7),-31+i*4,14,-28+i*4,10,1);
    Line(g,C(0xE477A7),20+i*4,14,23+i*4,10,1);
   }
   using(var p=new Pen(C(0x9367AA),1.8f))g.DrawArc(p,-5,7,10,8,7,166);
   var bow=g.Save();g.TranslateTransform(34,-25);g.RotateTransform(-16);
   using(var ribbon=new SolidBrush(C(0xDD599A))){
    g.FillPolygon(ribbon,new[]{new Point(-14,-8),new Point(0,-2),new Point(14,-8),new Point(13,8),new Point(0,3),new Point(-13,8)});
   }
   Dot(g,C(0xF8AECE),0,0,4);
   g.Restore(bow);
   g.Restore(state);
  }
 }
 public static class Branding {
  public static void WriteIco(string filename){
   int[] dims={16,24,32,48,64,128,256};
   using(var output=new BinaryWriter(File.Create(filename))){
    output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)dims.Length);
    int offset=6+16*dims.Length;var frames=new byte[dims.Length][];
    for(int i=0;i<dims.Length;i++){
     int d=dims[i];
     using(var bitmap=new Bitmap(d,d))using(var g=Graphics.FromImage(bitmap))using(var ms=new MemoryStream()){
      g.SmoothingMode=SmoothingMode.AntiAlias;Art.Mark(g,0,0,d);
      bitmap.Save(ms,System.Drawing.Imaging.ImageFormat.Png);frames[i]=ms.ToArray();
     }
     output.Write((byte)d);output.Write((byte)d);output.Write((ushort)0);
     output.Write((ushort)1);output.Write((ushort)32);output.Write(frames[i].Length);output.Write(offset);offset+=frames[i].Length;
    }
    foreach(var bytes in frames)output.Write(bytes);
   }
  }
 }
}
