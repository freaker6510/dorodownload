using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Shiying {
 public sealed class YoutubeAccount : Form {
  const string Home="https://www.youtube.com/";
  readonly WebView2 web=new WebView2 { Dock=DockStyle.Fill };
  readonly Button done=new Button {Text="登录完成",Width=120,Dock=DockStyle.Right,Enabled=false};
  readonly Label message=new Label {Text="请在 YouTube 官方页面登录",Dock=DockStyle.Fill,TextAlign=System.Drawing.ContentAlignment.MiddleLeft};
  string[] rows;
  readonly bool clear;
  public static string[] Open(Form owner,bool clear){
   using(var dialog=new YoutubeAccount(clear)){
    dialog.ShowDialog(owner);
    return dialog.rows;
   }
  }
  YoutubeAccount(bool clear){
   this.clear=clear;
   Text="YouTube 账号"; Width=940; Height=740;
   StartPosition=FormStartPosition.CenterParent;
   var top=new Panel{Dock=DockStyle.Top,Height=42};
   top.Controls.Add(message);top.Controls.Add(done);
   Controls.Add(web);Controls.Add(top);
   done.Click+=Confirm;
   Shown+=Initialize;
  }
  async void Initialize(object sender,EventArgs args){
   try{
    web.CreationProperties=new CoreWebView2CreationProperties{
     UserDataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Shiying","YoutubeWeb")
    };
    await web.EnsureCoreWebView2Async();
    if(IsDisposed)return;
    var core=web.CoreWebView2;
    if(clear){
     await core.Profile.ClearBrowsingDataAsync();
     rows=new[]{String.Empty};Close();return;
    }
    core.Settings.AreDevToolsEnabled=false;
    core.DownloadStarting+=(s,e)=>e.Cancel=true;
    core.NewWindowRequested+=(s,e)=>{
     e.Handled=true;
     string target=e.Uri;
     if(IsLoginPage(target))BeginInvoke(new Action(()=>{if(!IsDisposed)core.Navigate(target);}));
    };
    core.NavigationStarting+=(s,e)=>{
     if(IsLoginPage(e.Uri))return;
     e.Cancel=true;
     message.Text="登录跳转被拦截。可关闭窗口后重新登录。";
    };
    core.NavigationCompleted+=(s,e)=>{
     if(e.IsSuccess&&core.Source.StartsWith("https://accounts.google.com/"))
      message.Text="请按 Google 页面提示确认，跳回 YouTube 后再点「登录完成」。";
     else if(e.IsSuccess&&core.Source.StartsWith(Home))
      message.Text="YouTube 页面已打开，完成登录后点「登录完成」。";
     else if(!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)
      message.Text="官方页面加载失败，请检查网络后重新登录。";
    };
    core.Navigate(Home+"signin");
    done.Enabled=true;
   }catch{
    if(!IsDisposed)message.Text="无法打开账号页面，请检查网络和 WebView2。";
   }
  }
  static bool IsLoginPage(string address){
   Uri uri;
   if(!Uri.TryCreate(address,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!="")return false;
   switch(uri.Host){
    case "accounts.google.com":
    case "consent.google.com":
    case "accounts.youtube.com":
    case "consent.youtube.com":
    case "www.youtube.com":
    case "youtube.com":
    case "m.youtube.com":
     return true;
    default:
     return false;
   }
  }
  async void Confirm(object sender,EventArgs args){
   done.Enabled=false;
   try{
    var cookies=await web.CoreWebView2.CookieManager.GetCookiesAsync(Home);
    if(IsDisposed)return;
    var result=new List<string>();
    bool login=false;
    foreach(var cookie in cookies){
     if(!String.Equals(cookie.Domain.TrimStart('.'),"youtube.com",StringComparison.OrdinalIgnoreCase)&&
        !String.Equals(cookie.Domain.TrimStart('.'),"www.youtube.com",StringComparison.OrdinalIgnoreCase))continue;
     if(!cookie.IsSession&&cookie.Expires.ToUniversalTime()<=DateTime.UtcNow)continue;
     if(cookie.Name=="LOGIN_INFO"&&!String.IsNullOrEmpty(cookie.Value))login=true;
     long expiry=cookie.IsSession?0:new DateTimeOffset(cookie.Expires.ToUniversalTime()).ToUnixTimeSeconds();
     result.Add(String.Join("\t",new[]{(cookie.IsHttpOnly?"#HttpOnly_":"")+cookie.Domain,
      cookie.Domain.StartsWith(".")?"TRUE":"FALSE",cookie.Path,cookie.IsSecure?"TRUE":"FALSE",
      expiry.ToString(CultureInfo.InvariantCulture),cookie.Name,cookie.Value}));
    }
    if(login){rows=result.ToArray();Close();return;}
    message.Text="尚未检测到 YouTube 登录。完成官方页面的登录后，再点「登录完成」。";
   }catch{
    if(!IsDisposed)message.Text="暂时无法确认登录状态，请重试。";
   }finally{if(!IsDisposed)done.Enabled=true;}
  }
 }
}


