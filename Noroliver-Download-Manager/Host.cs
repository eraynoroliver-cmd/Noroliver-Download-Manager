using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;
using System.Threading;
public class Msg {public string url;public long size;public bool manual;}
class Host{
 public const string Origin="chrome-extension://odohpmkihhbcelgiobkldpddghhgcjma/";
 static bool Send(string j){
  var m=new JavaScriptSerializer().Deserialize<Msg>(j);
  Uri u;if(!Uri.TryCreate(m.url,UriKind.Absolute,out u)||u.UserInfo!=""||(u.Scheme!="http"&&u.Scheme!="https")||m.url.Length>16000)return false;
  using(var p=new NamedPipeClientStream(".","Noroliver.NDM2."+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value,PipeDirection.InOut,PipeOptions.None,System.Security.Principal.TokenImpersonationLevel.Identification)){
   try{p.Connect(250);}catch(TimeoutException){
    string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NDM.exe");
    var t=Type.GetTypeFromProgID("Shell.Application");
    t.InvokeMember("ShellExecute",System.Reflection.BindingFlags.InvokeMethod,null,Activator.CreateInstance(t),new object[]{exe,"--browser",Path.GetDirectoryName(exe),"open",1});
    p.Connect(4500);
   }
   var w=new BinaryWriter(p);w.Write(u.AbsoluteUri);w.Write(m.size);w.Write(m.manual);w.Flush();
   return p.ReadByte()==1;
  }
 }
 static void Main(string[] args){
  if(args.Length<1||args[0]!=Origin)return;
  bool ok=false;
  try{var r=new BinaryReader(Console.OpenStandardInput());int n=r.ReadInt32();if(n>0&&n<=100000)ok=Send(Encoding.UTF8.GetString(r.ReadBytes(n)));}catch{}
  var o=new BinaryWriter(Console.OpenStandardOutput());var b=Encoding.UTF8.GetBytes(ok?"{\"ok\":true}":"{\"ok\":false}");o.Write(b.Length);o.Write(b);o.Flush();
 }
}
