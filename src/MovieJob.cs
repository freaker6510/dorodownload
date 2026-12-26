using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
namespace Shiying {
 public static class MovieJob {
  public static Process Start(string exe,string args,string folder,string info,string output,string errors) {
   var cfg=new ProcessStartInfo(exe,args) {
    UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=folder,
    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
    StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
   };
   Process p=new Process{StartInfo=cfg};
   p.OutputDataReceived+=(s,e)=>Log(e.Data,output);
   p.ErrorDataReceived+=(s,e)=>Log(e.Data,errors);
   p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
   byte[] message=new UTF8Encoding(false).GetBytes(info+"\n");
   try{p.StandardInput.BaseStream.Write(message,0,message.Length);}
   finally{p.StandardInput.Close();}
   return p;
  }
  static void Log(string line,string file) {
   if(line==null)return;
   string clean=Regex.Replace(line,@"https?://\S+","[CDN]",RegexOptions.IgnoreCase);
   try{File.AppendAllText(file,clean+Environment.NewLine,new UTF8Encoding(false));}
   catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
