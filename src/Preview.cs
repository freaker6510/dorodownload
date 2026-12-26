using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Shiying.UI {
 public sealed class Preview {
  public string Platform="",Title="",Author="",Page="",Profile="",Thumbnail="",Duration="",Series="",Episode="",Detail="",Facts="";
  public Chapter[] Chapters=new Chapter[0];
  public Bitmap Poster;
  public void DisposeImage(){if(Poster!=null){Poster.Dispose();Poster=null;}}
 }
 // Only public metadata is requested automatically. The authenticated download path is separate.
 internal sealed class Lookup {
  readonly bool vip,login;
  bool direct;
  readonly string bin;
  readonly CancellationToken ct;
  readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=6291456};
  public Lookup(string dir,bool signedIn,bool member,CancellationToken cancel){
   bin=dir;vip=member;login=signedIn;ct=cancel;
  }
  static readonly Regex Link=new Regex(@"(?<![a-zA-Z0-9./_-])(?:https?://)?(?:(?:www|m|music|mobile)\.)?(?:bilibili\.com/(?:video/(?:bv[\da-z]{10}|av\d+)|bangumi/play/(?:ss|ep)\d+)|b23\.tv/[\w-]+|youtube\.com/(?:watch\?(?:[^#\s]*?&)?v=|shorts/|live/|embed/)[\w-]{11}|youtu\.be/[\w-]{11}|(?:x|twitter)\.com/(?:[a-z0-9_]+|i/web)/status/\d+(?:/video/\d+)?)(?:/?\?[a-z0-9./_?&=%#-]*)?",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  public static string Parse(string input){
   if(String.IsNullOrWhiteSpace(input)||input.Length>16384)return "";
   string cleaned=Regex.Replace(WebUtility.HtmlDecode(input).Replace("\\?","?").Replace("\\&","&"),@"[\u200B-\u200D\uFEFF]","");
   var m=Link.Match(cleaned);if(!m.Success)return "";
   string text=Regex.Replace(m.Value,@"^https?://","",RegexOptions.IgnoreCase);
   Uri u;if(!Uri.TryCreate("https://"+text,UriKind.Absolute,out u))return "";
   if(u.Host=="b23.tv")return u.GetLeftPart(UriPartial.Path);
   if(u.Host.EndsWith("bilibili.com")){
    string path=Regex.Replace(u.AbsolutePath.TrimEnd('/'),@"^/(?:video/(?:bv|av)|bangumi/play/(?:ss|ep))",x=>x.Value.ToLowerInvariant().Replace("/bv","/BV"),RegexOptions.IgnoreCase);
    Match part=Regex.Match(u.Query,@"(?:[?&])p=([1-9]\d*)(?:&|$)");
    return "https://www.bilibili.com"+path+(part.Success&&path.StartsWith("/video/")?"/?p="+part.Groups[1].Value:"");
   }
   if(u.Host.EndsWith("youtube.com")||u.Host=="youtu.be"){
    Match id=Regex.Match(text,@"(?:[?&]v=|/)([\w-]{11})(?:[/?&#]|$)",RegexOptions.IgnoreCase);
    return id.Success?"https://www.youtube.com/watch?v="+id.Groups[1].Value:"";
   }
   return "https://x.com"+u.AbsolutePath;
  }
  static string Str(Map map,string key){
   if(map==null||!map.ContainsKey(key))return "";
   return Regex.Replace(Convert.ToString(map[key])??"",@"\s+"," ").Trim();
  }
  static int Num(Map m,string key){int n;return Int32.TryParse(Str(m,key),out n)?n:0;}
  static Map Obj(Map m,string k){return m!=null&&m.ContainsKey(k)?m[k] as Map:null;}
  static IEnumerable<Map> Rows(Map m,string k){
   var a=(m!=null&&m.ContainsKey(k))?m[k] as System.Collections.IEnumerable:null;
   return a==null?Enumerable.Empty<Map>():a.OfType<Map>();
  }
  static string First(params string[] all){return all.FirstOrDefault(s=>s!=""&&s!="NA"&&s!=null)??"";}
  static string Fields(params string[] all){return String.Join("    ·    ",all.Where(s=>!String.IsNullOrEmpty(s)).Distinct());}
  static string Clock(int n){return n<=0?"":TimeSpan.FromSeconds(n).ToString(n>=3600?@"hh\:mm\:ss":@"mm\:ss");}
  public static bool PublicPage(string s){
   Uri u;
   if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||!String.IsNullOrEmpty(u.UserInfo))return false;
   return new[]{"bilibili.com","www.bilibili.com","space.bilibili.com","www.youtube.com","youtube.com","x.com","twitter.com","www.twitter.com"}.Contains(u.Host);
  }
  static bool ImageHost(string s){
   Uri u;if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!=""||!u.IsDefaultPort)return false;
   return new[]{".hdslb.com",".ytimg.com",".twimg.com",".biliimg.com",".ggpht.com"}.Any(host=>u.Host.EndsWith(host,StringComparison.OrdinalIgnoreCase));
  }
  HttpWebRequest Request(string url,bool isBili){
   ct.ThrowIfCancellationRequested();
   var req=(HttpWebRequest)WebRequest.Create(url);
   req.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36";
   req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   req.Timeout=6500;req.ReadWriteTimeout=6500;req.AllowAutoRedirect=false;
   if(isBili){req.Referer="https://www.bilibili.com/";if(direct)req.Proxy=null;}
   return req;
  }
  byte[] Get(string url,bool bili){
   var req=Request(url,bili);
   using(ct.Register(req.Abort))using(var r=(HttpWebResponse)req.GetResponse()){
    if(r.StatusCode!=HttpStatusCode.OK||r.ContentLength>6000000)throw new InvalidDataException();
    using(var body=r.GetResponseStream())using(var ms=new MemoryStream()){
     var buf=new byte[16384];int count;
     while((count=body.Read(buf,0,buf.Length))>0){
      ct.ThrowIfCancellationRequested();if(ms.Length+count>6000000)throw new InvalidDataException();
      ms.Write(buf,0,count);
     }
     return ms.ToArray();
    }
   }
  }
  Map Data(string url,bool bili){return json.Deserialize<Map>(Encoding.UTF8.GetString(Get(url,bili)));}
  public Bitmap Cover(Preview p){
   string src=p.Thumbnail;
   if(src.StartsWith("//"))src="https:"+src;
   if(src.StartsWith("http://"))src="https://"+src.Substring(7);
   if(!ImageHost(src))return null;
   bool bili=p.Platform=="哔哩哔哩";
   string jpg=src;
   if(src.Contains(".ytimg.com/vi_webp/"))jpg=src.Replace("/vi_webp/","/vi/").Replace(".webp",".jpg");
   if(bili&&src.IndexOf('?')<0)jpg=src+"@640w_360h_1c.jpg";
   foreach(string url in new[]{jpg,src}.Distinct()){
    try{
     using(var ms=new MemoryStream(Get(url,bili)))using(var im=Image.FromStream(ms,false,true)){
      if(im.Width>8192||im.Height>8192||im.Width<40||im.Height<20)continue;
      int w=Math.Min(800,im.Width),h=Math.Max(1,im.Height*w/im.Width);
      if(h>1800)continue;
      return new Bitmap(im,w,h);
     }
    }catch{ct.ThrowIfCancellationRequested();}
   }
   return null;
  }
  void Bili(Preview p){
   Uri u=new Uri(p.Page);string key=u.AbsolutePath.TrimEnd('/').Split('/').Last();
   if(u.AbsolutePath.StartsWith("/video/")){
    var d=Obj(Data("https://api.bilibili.com/x/web-interface/view?"+(key.StartsWith("av")?"aid="+key.Substring(2):"bvid="+key),true),"data");
    if(d==null)return;
    p.Title=Str(d,"title");p.Thumbnail=Str(d,"pic");
    var up=Obj(d,"owner");p.Author=Str(up,"name");
    if(Regex.IsMatch(Str(up,"mid"),@"^\d+$"))p.Profile="https://space.bilibili.com/"+Str(up,"mid");
    p.Duration=Clock(Num(d,"duration"));
    int published=Num(d,"pubdate"),views=Num(Obj(d,"stat"),"view");
    p.Facts=Fields(Str(d,"tname"),published>0?DateTimeOffset.FromUnixTimeSeconds(published).ToLocalTime().ToString("yyyy-MM-dd"):"",
     views>0?(views>=10000?(views/10000d).ToString("0.#")+" 万":views.ToString())+" 次播放":"");
    if(u.Query.StartsWith("?p=")){
     var page=Rows(d,"pages").FirstOrDefault(x=>Str(x,"page")==u.Query.Substring(3));
     if(page!=null){p.Detail="P"+Str(page,"page")+"   "+Str(page,"part");p.Duration=Clock(Num(page,"duration"));}
    }
    return;
   }
   bool ss=key.StartsWith("ss");
   var series=Obj(Data("https://api.bilibili.com/pgc/view/web/season?"+(ss?"season_id":"ep_id")+"="+key.Substring(2),true),"result");
   if(series==null)return;
   var episodes=Rows(series,"episodes").Where(x=>Regex.IsMatch(Str(x,"id"),@"^\d+$")).GroupBy(x=>Str(x,"id")).Select(g=>g.First()).ToList();
   var ep=ss?episodes.FirstOrDefault():episodes.FirstOrDefault(x=>Str(x,"id")==key.Substring(2));
   var owner=Obj(series,"up_info");
   p.Series=p.Title=Str(series,"title");p.Author=Str(owner,"uname");
   if(Regex.IsMatch(Str(owner,"mid"),@"^[1-9]\d*$"))p.Profile="https://space.bilibili.com/"+Str(owner,"mid");
   p.Episode=ss?"":Str(ep,"id");
   string rating=Str(Obj(series,"rating"),"score");
   string publishedAt=Str(Obj(series,"publish"),"pub_time_show");
   p.Facts=Fields(Str(series,"type_name"),String.Join(" / ",Rows(series,"areas").Select(x=>Str(x,"name"))),
    Regex.IsMatch(publishedAt,@"\d{4}")?publishedAt:"",rating!=""&&rating!="0"?rating+" 分":"");
   p.Thumbnail=First(Str(ep,"cover"),Str(series,"bkg_cover"),Str(series,"cover"));
   if(!ss||episodes.Count==1)p.Duration=Clock(Num(ep,"duration")/1000);
   if(episodes.Count>1){
    p.Detail=ss?"全 "+episodes.Count+" 集":("第 "+Str(ep,"title")+" 集   "+Str(ep,"long_title")).Trim();
    if(!ss&&ep!=null)p.Title+="   "+p.Detail;
    if(!ss&&ep==null)p.Detail="此链接不在正片列表中";
    p.Chapters=episodes.Select(x=>new Chapter{Id=Str(x,"id"),Number=Str(x,"title"),Name=Str(x,"long_title"),
     Seconds=Num(x,"duration")/1000,State=Cinema.Availability(Obj(series,"rights"),x,vip,login)}).ToArray();
   }else p.Detail=Str(series,"season_title");
  }
  void Extract(Preview p){
   if(!PublicPage(p.Page)||!Regex.IsMatch(p.Page,@"^https://[a-zA-Z0-9./_?&=%#-]+$"))return;
   string flags=p.Platform=="哔哩哔哩"&&direct?" --proxy \"\"":"";
   string args="--ignore-config --simulate --no-playlist --playlist-items 1 --encoding utf-8 --no-warnings --socket-timeout 6 --retries 1 --extractor-retries 1 --print \"%(.{title,uploader,channel,uploader_url,channel_url,thumbnail,duration_string})j\""+flags+" \""+p.Page+"\"";
   var start=new ProcessStartInfo(Path.Combine(bin,"yt-dlp.exe"),args){CreateNoWindow=true,UseShellExecute=false,
    WorkingDirectory=bin,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
   ct.ThrowIfCancellationRequested();
   using(var proc=Process.Start(start)){
    var output=proc.StandardOutput.ReadToEndAsync();proc.BeginErrorReadLine();
    for(int i=0;!proc.WaitForExit(100);i++){
     if(ct.IsCancellationRequested||i>=180){
      try{proc.Kill();}catch(InvalidOperationException){}
      return;
     }
    }
    if(proc.ExitCode!=0||!output.Wait(1000))return;
    var m=json.Deserialize<Map>(output.Result);
    p.Title=Str(m,"title");p.Author=First(Str(m,"uploader"),Str(m,"channel"));
    p.Profile=First(Str(m,"channel_url"),Str(m,"uploader_url"));p.Thumbnail=Str(m,"thumbnail");
    p.Duration=Str(m,"duration_string");
   }
  }
  public Preview Read(string url){
   if(url.StartsWith("https://b23.tv/")||url.StartsWith("https://www.bilibili.com/")){
    var decision=BiliNetwork.ResolveAsync();
    decision.Wait(ct);direct=decision.Result;
   }
   if(url.StartsWith("https://b23.tv/")){
    var req=Request(url,true);
    using(ct.Register(req.Abort))using(var resp=(HttpWebResponse)req.GetResponse()){
     url=Parse(resp.Headers["Location"]);
     if(!url.StartsWith("https://www.bilibili.com/"))return null;
    }
   }
   if(!PublicPage(url))return null;
   var p=new Preview{Page=url,Platform=url.StartsWith("https://www.bilibili.com/")?"哔哩哔哩":url.StartsWith("https://www.youtube.com/")?"YouTube":"X"};
   try{
    if(p.Platform=="哔哩哔哩")Bili(p);
    else if(p.Platform=="YouTube"){
     Map m;
     try{
      m=Data("https://www.youtube.com/oembed?format=json&url="+Uri.EscapeDataString(url),false);
     }catch(WebException ex){
      ct.ThrowIfCancellationRequested();
      var res=ex.Response as HttpWebResponse;
      if(res!=null&&((int)res.StatusCode<500)){res.Dispose();throw;}
      if(res!=null)res.Dispose();
      if(ct.WaitHandle.WaitOne(350))ct.ThrowIfCancellationRequested();
      string id=url.Substring(url.LastIndexOf('=')+1);
      m=Data("https://www.youtube.com/oembed?url=https://youtu.be/"+id+"&format=json",false);
     }
     p.Title=Str(m,"title");p.Author=Str(m,"author_name");p.Profile=Str(m,"author_url");p.Thumbnail=Str(m,"thumbnail_url");
    }
   }catch{ct.ThrowIfCancellationRequested();}
   if(p.Title==""&&p.Page.IndexOf("/bangumi/play/")<0)Extract(p);
   if(!PublicPage(p.Profile))p.Profile="";
   return p.Title==""?null:p;
  }
 }
}
