using System;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Security.Principal;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Ndm{
 static string home=AppDomain.CurrentDomain.BaseDirectory;
 static void Register(){
  string path=Path.Combine(home,"ndm-host.json");
  string json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new{ name="com.noroliver.ndm", description="Noroliver Download Manager",path=Path.Combine(home,"NDMHost.exe"),type="stdio",allowed_origins=new[]{"chrome-extension://odohpmkihhbcelgiobkldpddghhgcjma/"}});
  if(!File.Exists(path)||File.ReadAllText(path)!=json)File.WriteAllText(path,json,new UTF8Encoding(false));
  using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Google\Chrome\NativeMessagingHosts\com.noroliver.ndm"))k.SetValue("",path);
 }
 void Listen(){
  Task.Factory.StartNew(()=>{
   var sid=WindowsIdentity.GetCurrent().User;var acl=new PipeSecurity();
   acl.SetAccessRuleProtection(true,false);acl.AddAccessRule(new PipeAccessRule(sid,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
   while(!closing){
    NamedPipeServerStream p=null;
    try{p=new NamedPipeServerStream("Noroliver.NDM2."+sid.Value,PipeDirection.InOut,16,PipeTransmissionMode.Byte,PipeOptions.None,4096,4096,acl);p.WaitForConnection();Serve(p);}
    catch{if(p!=null)p.Dispose();Thread.Sleep(400);}
   }
  },TaskCreationOptions.LongRunning);
 }
 void Serve(NamedPipeServerStream p){
  Task.Run(()=>{
   using(p)try{
    var r=new BinaryReader(p);string url=r.ReadString();long size=r.ReadInt64();bool manual=r.ReadBoolean();
    Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.UserInfo!=""||(u.Scheme!="http"&&u.Scheme!="https")||url.Length>16000){p.WriteByte(0);return;}
    Entry x=null;
    w.Dispatcher.Invoke(new Action(()=>{
     if(closing||readOnly||lib.Items.Any(y=>y.Url==url&&y.Stage!="Tamamlandı"&&y.Stage!="Hata"))return;
     if(!manual&&lib.Items.Count(y=>y.M!=null)>=lib.Parallel)return;
     var name=u.Segments.Last().Trim('/');
     x=new Entry{Url=url,Limit=lib.Limit,Folder=lib.Folder,FileName=name==""?u.Host:name,Expected=size};
     lib.Items.Add(x);nav.SelectedIndex=0;search.Clear();cat="Tüm türler";B("Category").Content=cat+"  ▾";Refresh();jobs.SelectedItem=x;Save();Pump();
     if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
    }));
    bool ok=false;
    for(int i=0;x!=null&&i<145;i++){
     bool done=false;
     w.Dispatcher.Invoke(new Action(()=>{
      ok=!readOnly&&(manual||x.Stage=="Tamamlandı"||(x.M!=null&&x.M.Bytes>0&&x.M.Total>=0&&x.M.State.StartsWith("İndiriliyor"))||(x.M!=null&&x.M.Bytes>0&&x.M.State.StartsWith("Tek akış")));
      done=ok||x.Stage=="Hata"||x.Pausing||closing;
     }));
     if(done)break;Thread.Sleep(100);
    }
    if(!ok&&x!=null)w.Dispatcher.Invoke(new Action(()=>{if(x.Stage=="Tamamlandı"){ok=true;return;}if(x.M!=null){x.Pausing=true;x.M.Stop.Cancel();}else if(x.Stage=="Kuyrukta")x.Stage="Duraklatıldı";Save();Refresh();}));
    p.WriteByte(ok?(byte)1:(byte)0);
   }catch{}
  });
 }
 void Extras(){
  B("Torrent").Click+=(s,e)=>{var d=new OpenFileDialog{Filter="BitTorrent (*.torrent)|*.torrent",Multiselect=true};if(d.ShowDialog()==true)Add(String.Join(Environment.NewLine,d.FileNames));};
  B("Chrome").Click+=(s,e)=>{Register();Clipboard.SetText(Path.Combine(home,"Chrome"));Process.Start("explorer.exe","\""+Path.Combine(home,"Chrome")+"\"");MessageBox.Show("Chrome'da chrome://extensions adresini açın. Geliştirici modunu açıp Paketlenmemiş öğe yükle seçeneğini kullanın. Klasör adresi panoya kopyalandı. Ctrl + V ile yapıştırın.","NDM • Chrome");};
  w.PreviewDrop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){var files=((string[])e.Data.GetData(DataFormats.FileDrop)).Where(f=>f.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase)).ToArray();if(files.Length>0){Add(String.Join(Environment.NewLine,files));e.Handled=true;}}};
 }
}
partial class Motor {
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint attrs,IntPtr template);
 static void Mark(string path){
  using(var h=CreateFile(path+":Zone.Identifier",0x40000000,1,IntPtr.Zero,2,128,IntPtr.Zero)){
   if(h.IsInvalid)return;
   using(var fs=new FileStream(h,FileAccess.Write)){var b=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");fs.Write(b,0,b.Length);}
  }
 }
 public long Expected;
 public static bool IsTorrent(Uri u){return u.Scheme=="magnet"||(u.IsFile&&!u.IsUnc&&u.LocalPath.EndsWith(".torrent",StringComparison.OrdinalIgnoreCase));}
 public static string TorrentName(Uri u){
  if(u.IsFile)return Path.GetFileNameWithoutExtension(u.LocalPath);
  var m=Regex.Match(u.Query,@"[?&]dn=([^&]+)",RegexOptions.IgnoreCase);
  return Clean(m.Success?WebUtility.UrlDecode(m.Groups[1].Value):"Magnet "+Digest(u.AbsoluteUri).Substring(0,8));
 }
 void Torrent(Uri u,string folder){
  Name=TorrentName(u);Count=1;State="Torrent • eşler aranıyor";
  var path=Path.Combine(folder,"NDM-Torrent-"+Digest(u.AbsoluteUri).Substring(0,12));
  Directory.CreateDirectory(path);
  if(u.IsFile&&!File.Exists(u.LocalPath))throw new Exception("Torrent dosyası bulunamadı.");
  var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","aria2c.exe");
  if(!File.Exists(exe))throw new Exception("engine klasöründe aria2c.exe bulunamadı.");
  var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=path};
  psi.Arguments="--no-conf=true --enable-color=false --show-console-readout=true --human-readable=false --summary-interval=1 --console-log-level=notice --seed-time=0 --enable-rpc=false --auto-save-interval=1 --bt-save-metadata=true --bt-load-saved-metadata=true --check-integrity=true --allow-overwrite=false --file-allocation=none --stop-with-process="+Process.GetCurrentProcess().Id+" --dir=. --bt-max-peers=55 "+(Traffic.Cap>0?"--max-download-limit="+Traffic.Cap+"K ":"")+(u.IsFile?"--torrent-file=\""+u.LocalPath+"\"":"\""+u.AbsoluteUri+"\"");
  using(var process=new Process{StartInfo=psi}){
   DataReceivedEventHandler read=(s,e)=>{
    if(e.Data==null)return;
    var m=Regex.Match(e.Data,@"(\d+)B?/(\d+)B?.*?CN:(\d+)");
    if(m.Success){long b,t;int a;if(long.TryParse(m.Groups[1].Value,out b)&&long.TryParse(m.Groups[2].Value,out t)&&int.TryParse(m.Groups[3].Value,out a)){
     Active=a;Count=Math.Max(Count,a);State="BitTorrent • "+a+" bağlantı";
     if(t>0){Total=t;Interlocked.Exchange(ref Bytes,b);}
    }}
   };
   process.OutputDataReceived+=read;process.ErrorDataReceived+=read;Token.ThrowIfCancellationRequested();
   process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
   using(Token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}}))process.WaitForExit();
   Token.ThrowIfCancellationRequested();
   if(process.ExitCode!=0)throw new Exception("Torrent tamamlanamadı. aria2 hata kodu "+process.ExitCode+". Dosyayı ve eşleri kontrol edin.");
  }
  var files=Directory.GetFiles(path,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".aria2")&&!f.EndsWith(".torrent")&&!f.EndsWith(".dht")).ToArray();
  if(files.Length==0)throw new Exception("Torrent içeriği bulunamadı.");
  foreach(var f in files)Mark(f);Total=Bytes=files.Sum(f=>new FileInfo(f).Length);Active=0;Output=files.Length==1?files[0]:path;
  if(files.Length==1)Name=Path.GetFileName(Output);
  State="Tamamlandı";
 }
}

