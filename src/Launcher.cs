using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
[assembly:System.Reflection.AssemblyTitle("dorodownload")]
[assembly:System.Reflection.AssemblyProduct("dorodownload")]
[assembly:System.Reflection.AssemblyVersion("3.9.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("3.9.0.0")]
class Entry {
 [STAThread] static void Main(){
 string dir=AppDomain.CurrentDomain.BaseDirectory;
 try{
 var p=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -STA -File \""+Path.Combine(dir,"app.ps1")+"\"");
 p.CreateNoWindow=true;p.UseShellExecute=false;p.WorkingDirectory=dir;p.RedirectStandardError=true;
 using(var child=Process.Start(p)){string s=child.StandardError.ReadToEnd();child.WaitForExit();if(child.ExitCode!=0)MessageBox.Show(s,"dorodownload");}
 }catch(Exception e){MessageBox.Show(e.Message);}
 }
}








