using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Shiying {
 // This decision is process-local. Neither Windows settings nor the default proxy are written.
 public static class BiliNetwork {
  const string zone="https://api.bilibili.com/x/web-interface/zone";
  static readonly object gate=new object();
  static Task<bool> current;
  static DateTime expires;
  static BiliNetwork(){
   try{NetworkChange.NetworkAddressChanged+=(s,e)=>Reset();}catch(NetworkInformationException){}
  }
  public static void Reset(){lock(gate){current=null;}}
  public static Task<bool> ResolveAsync(){
   lock(gate){
    if(current!=null&&(!current.IsCompleted||expires>DateTime.UtcNow))return current;
    expires=DateTime.UtcNow.AddMinutes(3);
    current=Task.Run(()=>Decide(ProbeDirect));
    return current;
   }
  }
  public static bool Direct {get{return ResolveAsync().GetAwaiter().GetResult();}}
  // Only a positive mainland result selects direct mode. Otherwise let the system route the request.
  internal static bool Decide(Func<string> read){
   try{
    var obj=new JavaScriptSerializer{MaxJsonLength=32768}.Deserialize<Dictionary<string,object>>(read());
    object code,payload,country;
    if(obj==null||!obj.TryGetValue("code",out code)||Convert.ToString(code)!="0"||!obj.TryGetValue("data",out payload))return false;
    var d=payload as Dictionary<string,object>;
    return d!=null&&d.TryGetValue("country_code",out country)&&Convert.ToString(country)=="86";
   }catch(WebException ex){
    if(ex.Response!=null)ex.Response.Dispose();return false;
   }catch(Exception){return false;}
  }
  static string ProbeDirect(){
   var req=(HttpWebRequest)WebRequest.Create(zone+"?_="+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
   req.Proxy=null;req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
   req.Timeout=2100;req.ReadWriteTimeout=2100;req.KeepAlive=false;
   req.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36";
   req.Referer="https://www.bilibili.com/";
   using(new Timer(_=>req.Abort(),null,2400,Timeout.Infinite))
   using(var response=(HttpWebResponse)req.GetResponse()){
    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>32768)return "";
    using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
     var buf=new char[32769];
     int n=reader.ReadBlock(buf,0,buf.Length);
     return n<buf.Length?new string(buf,0,n):"";
    }
   }
  }
 }
}
