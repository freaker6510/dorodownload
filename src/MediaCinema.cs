using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Linq;
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Shiying {
 public class Chapter {
  public string Id,Name,Number,State;
  public int Seconds;
 }
 public class Access {
  public Chapter[] Chapters=new Chapter[0];
  public string Series="";
  public string Region="",Account="未验证",Error="",Title="",Episode="",Play="",Season="",Agent="";
  public bool Login,Vip,Mainland,Allowed,WebOnly,Direct;
  public int Duration;
 }
 public sealed class Cinema:Form {
  const string api="https://api.bilibili.com",login="https://passport.bilibili.com/login";
  readonly WebView2 web=new WebView2();
  readonly Label label=new Label();
  readonly Button verify=new Button();
  readonly Access result=new Access();
  readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=8388608};
  readonly string key,profile;
  CoreWebView2 core;
  string pending;
  TaskCompletionSource<string> response;
  bool interactive,finished;
  public static Access Check(Form parent,string key,bool test) {
   if(!Regex.IsMatch(key,@"^((?:list)?(?:ss|ep)\d+|login|account|clear)$"))throw new ArgumentException();
   using(var form=new Cinema(key,test)){
    if(parent==null||!parent.Visible) form.ShowDialog();else form.ShowDialog(parent);
    if(!form.finished)form.result.Error="已取消验证。";
    return form.result;
   }
  }
  Cinema(string k,bool test){
   key=k;
   profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shiying",test?"CheckGuestWeb":"BiliWeb");
   Text="拾影    ·    哔哩哔哩账号";BackColor=Color.White;Font=new Font("Microsoft YaHei UI",10);
   ClientSize=new Size(510,102);StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;MinimizeBox=false;
   FormBorderStyle=FormBorderStyle.FixedDialog;
   label.Text="正在连接哔哩哔哩…";label.ForeColor=Color.FromArgb(18,57,100);
   label.SetBounds(22,16,460,40);
   verify.Text="登录完成，验证账号";verify.SetBounds(770,10,185,38);verify.Visible=false;
   verify.Click+=delegate{if(interactive)Resume();};
   verify.FlatStyle=FlatStyle.Flat;verify.BackColor=Color.FromArgb(56,90,233);verify.ForeColor=Color.White;verify.FlatAppearance.BorderSize=0;var bar=new ProgressBar{Style=ProgressBarStyle.Marquee};bar.SetBounds(25,64,455,6);
   web.SetBounds(0,60,980,635);web.Visible=false;
   Controls.AddRange(new Control[]{web,bar,label,verify});
   if(test){Opacity=0;ShowInTaskbar=false;}
   Shown+=Init;
   FormClosed+=delegate{if(response!=null)response.TrySetCanceled();};
  }
  async void Init(object sender,EventArgs e){
   try{
    result.Direct=key!="clear"&&await BiliNetwork.ResolveAsync();
    if(IsDisposed||Disposing)return;
    web.CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=profile,Language="zh-CN",AdditionalBrowserArguments=result.Direct?"--no-proxy-server":""};
    await web.EnsureCoreWebView2Async(null);
    if(IsDisposed)return;
    core=web.CoreWebView2;result.Agent=core.Settings.UserAgent;
    core.Settings.AreDevToolsEnabled=false;core.IsMuted=true;core.Settings.AreDefaultScriptDialogsEnabled=false;core.PermissionRequested+=(s,a)=>{a.State=CoreWebView2PermissionState.Deny;};
    core.Settings.AreDefaultContextMenusEnabled=false;
    core.NewWindowRequested+=(s,a)=>{a.Handled=true;};
    core.DownloadStarting+=(s,a)=>{a.Cancel=true;};
    core.NavigationStarting+=(s,a)=>{
     Uri u;
     if(!Uri.TryCreate(a.Uri,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||
       !(u.Host=="bilibili.com"||u.Host.EndsWith(".bilibili.com",StringComparison.OrdinalIgnoreCase))||
       (!interactive&&a.Uri!=pending)){a.Cancel=true;}
    };
    core.WebResourceResponseReceived+=Receive;
    core.NavigationCompleted+=(s,a)=>{
     if(!interactive||!a.IsSuccess)return;
     if(new Uri(core.Source).Host=="www.bilibili.com") BeginInvoke(new Action(Resume));
    };
    if(key=="clear"){
     await core.Profile.ClearBrowsingDataAsync();result.Account="已退出";Finish("");return;
    }
    var zone=await Query("/x/web-interface/zone");
    var data=Child(zone,"data");
    result.Mainland=Str(data,"country_code")=="86";
    result.Region=result.Mainland?"中国大陆":Str(data,"country");
    if(result.Region.Length==0)result.Region="未知地区";
    if(!result.Mainland){
     BiliNetwork.Reset();
     Finish("B 站识别为"+result.Region+"。影片账号需要中国大陆网络，请检查网络后重试。");return;
    }
    if(key=="login"){
     interactive=true;ClientSize=new Size(980,695);CenterToScreen();
     label.Width=720;label.Text="B 站官方登录   /   "+result.Region+"     扫码后点击右侧按钮验证";
     verify.Visible=true;web.Visible=true;web.BringToFront();core.Navigate(login);return;
    }
    await Inspect();
   }catch(Exception ex){Fail(ex);}
  }
  async void Resume(){
   if(!interactive||IsDisposed)return;
   interactive=false;web.Visible=false;verify.Visible=false;
   ClientSize=new Size(510,102);CenterToScreen();label.Width=460;
   try{await Inspect();}catch(Exception ex){Fail(ex);}
  }
  void Fail(Exception ex){
   if(IsDisposed)return;
   BiliNetwork.Reset();
   Finish(ex is TimeoutException?"B 站响应超时，请重试。":"无法完成 B 站验证（"+ex.GetType().Name+"），请关闭旧登录窗口后重试。");
  }
  void Finish(string error){
   if(IsDisposed)return;
   result.Error=error;finished=true;Close();
  }
  async void Receive(object sender,CoreWebView2WebResourceResponseReceivedEventArgs args){
   var current=response;
   if(current==null||pending!=args.Request.Uri||args.Request.Method!="GET")return;
   try{
    if(args.Response.StatusCode!=200)throw new IOException();
    using(var stream=await args.Response.GetContentAsync())
    using(var reader=new StreamReader(stream,Encoding.UTF8)){
     string body=await reader.ReadToEndAsync();current.TrySetResult(body);
    }
   }catch(Exception ex){current.TrySetException(ex);}
  }
  async Task<Map> Query(string path){
   var t=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
   response=t;pending=path.StartsWith("https://")?path:api+path+(path.Contains("?")?"&":"?")+"_="+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
   var req=core.Environment.CreateWebResourceRequest(pending,"GET",null,"Referer: https://www.bilibili.com/\r\nCache-Control: no-cache\r\n");
   core.NavigateWithWebResourceRequest(req);
   if(await Task.WhenAny(t.Task,Task.Delay(12000))!=t.Task)throw new TimeoutException();
   string body=await t.Task;response=null;
      if(path.StartsWith("https://")){
    var match=Regex.Match(body,@"const\s+playurlSSRData\s*=\s*(\{[^\r\n]+\})");
    if(!match.Success)throw new InvalidDataException();
    return Child(json.Deserialize<Map>(match.Groups[1].Value),"data");
   }
   return json.Deserialize<Map>(body);
  }
  static Map Child(Map map,string key){return map!=null&&map.ContainsKey(key)?map[key] as Map:null;}
  static string Str(Map map,string key){return map!=null&&map.ContainsKey(key)?Convert.ToString(map[key]):"";}
  static bool Yes(Map map,string key){return Str(map,key)=="1"||Str(map,key)=="True";}
  static bool No(Map map,string name){return Str(map,name)=="0"||Str(map,name)=="False";}
  static bool Protected(Map data){
   if(data==null)return false;
   foreach(var key in new[]{"drm","is_drm","drm_tech_type","is_encrypted","drm_type","content_protection","pssh"}){
    string value=Str(data,key);
    if(value!=""&&value!="0"&&value!="False"&&value!="false"&&value!="none")return true;
   }
   return false;
  }
  public static string Availability(Map rights,Map episode,bool vip,bool loggedIn){
   var local=Child(episode,"rights");
   if(Yes(local,"area_limit")||No(rights,"can_watch")||No(local,"can_watch"))return "地区受限";
   if(Protected(episode)||Protected(local)||Protected(rights))return "DRM 保护";
   if(Yes(rights,"only_vip_download")&&!vip)return "需大会员";
   if(!Yes(rights,"allow_download")||!Yes(local,"allow_download")){
    if(!loggedIn)return "需登录";
    if(!Yes(rights,"can_watch"))return "权限未确认";
    return "网页待核验";
   }
   return "待选择";
  }
  async Task Inspect(){
   label.Text=result.Region+"    /    正在核对影片账号…";
   var nav=await Query("/x/web-interface/nav");
   var user=Child(nav,"data");
   if(Str(nav,"code")!="0"&&Str(nav,"code")!="-101"){Finish("账号验证失败，B 站返回 "+Str(nav,"code"));return;}
   result.Login=Yes(user,"isLogin");
   result.Vip=result.Login&&Yes(user,"vipStatus");
   result.Account=result.Login?(result.Vip?"大会员":"已登录"):"未登录";
   if(key=="login"||key=="account"){Finish(result.Login?"":"未检测到有效登录，请点击「影片登录」扫码。");return;}
   label.Text=result.Region+"    /    "+result.Account+"    /    正在核对正片权限…";
   bool listing=key.StartsWith("list");
   string requested=listing?key.Substring(4):key;
   bool season=requested.StartsWith("ss");
   var info=await Query("/pgc/view/web/season?"+(season?"season_id":"ep_id")+"="+requested.Substring(2));
   var series=Child(info,"result");
   if(series==null||!series.ContainsKey("episodes")){Finish("影片资料不可用，B 站返回 "+Str(info,"code"));return;}
   var episodes=((System.Collections.IEnumerable)series["episodes"]).OfType<Map>()
    .Where(x=>Regex.IsMatch(Str(x,"id"),@"^\d+$")).GroupBy(x=>Str(x,"id")).Select(g=>g.First()).ToList();
   var ep=season?episodes.FirstOrDefault():episodes.FirstOrDefault(x=>Str(x,"id")==requested.Substring(2));
   var rights=Child(series,"rights");
   result.Season=Str(series,"season_id");result.Series=Str(series,"title");
   if(listing&&episodes.Count>1){
    result.Episode=season?"":Str(ep,"id");
    result.Chapters=episodes.Select(x=>new Chapter{
     Id=Str(x,"id"),Name=Str(x,"long_title"),Number=Str(x,"title"),
     Seconds=x.ContainsKey("duration")?Convert.ToInt32(x["duration"])/1000:0,
     State=Availability(rights,x,result.Vip,result.Login)
    }).ToArray();
    Finish("");return;
   }
   if(ep==null||!Regex.IsMatch(Str(ep,"id"),@"^\d+$")){Finish("找不到对应正片，请粘贴单集 ep 链接。");return;}
   result.Episode=Str(ep,"id");result.Title=Str(series,"title");
   if(Str(ep,"title")!="正片"){
    int n;string index=Int32.TryParse(Str(ep,"title"),out n)?"第"+n.ToString("D2")+"集":Str(ep,"title");
    result.Title+=" "+index+" "+Str(ep,"long_title");
   }
   result.Duration=Convert.ToInt32(ep["duration"])/1000;
   string availability=Availability(rights,ep,result.Vip,result.Login);
   result.WebOnly=availability=="网页待核验";
   if(availability!="待选择"&&!result.WebOnly){Finish(availability);return;}
   var reply=await Query("https://www.bilibili.com/bangumi/play/ep"+result.Episode);
   var play=Child(reply,"result")??Child(reply,"data");
      var video=Child(play,"video_info");
   string detail=Str(Child(play,"play_check"),"play_detail"),type=Str(play,"play_video_type");
   if(detail=="PLAY_PREVIEW"||type=="preview"||Yes(video,"is_preview")){
    Finish(result.Login?"B 站仅返回试看，已停止。请核对影片账号及本片权益。":"当前影片会话未登录，仅返回试看。请先点击「影片登录」。");return;
   }
   if(Yes(rights,"only_vip_download")&&!result.Vip){Finish("本片需要大会员下载权限，请验证影片账号。");return;}
   if(Str(reply,"code")!="0"||video==null||(detail!="PLAY_WHOLE"&&type!="whole")||
     (detail!=""&&detail!="PLAY_WHOLE")||(type!=""&&type!="whole")){
    Finish("B 站未确认正片权限，已停止。返回码 "+Str(reply,"code"));return;
   }
   var dash=Child(video,"dash");
   if(Protected(video)||Protected(play)||Protected(dash)){
    Finish("本片受 DRM 保护，已停止。");return;
   }
   if(result.WebOnly && (detail!="PLAY_WHOLE"||!No(video,"is_preview")||result.Duration<=0||
      dash==null||!dash.ContainsKey("duration")||Convert.ToDouble(dash["duration"])<result.Duration-5)){
    Finish("未确认完整网页正片，已停止。");return;
   }
   if(dash!=null)foreach(var name in new[]{"video","audio"}){
    if(!dash.ContainsKey(name))continue;
    var tracks=dash[name] as System.Collections.IEnumerable;
    if(tracks!=null&&tracks.OfType<Map>().Any(Protected)){
     Finish("媒体轨道有加密标记，已停止。");return;
    }
   }
   result.Play=json.Serialize(video);result.Allowed=true;Finish("");
  }
 }
}





