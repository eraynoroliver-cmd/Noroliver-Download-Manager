using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;

public partial class Motor {
 public long Bytes,Total=-1;
 public int Active,Count;
 public volatile string State="Sunucuya bağlanılıyor",Name="",Hash="",Output="";
 public readonly CancellationTokenSource Stop=new CancellationTokenSource();
 CancellationToken Token { get {return Stop.Token;} }
 string url,validator,dir;
 bool ranged;
 public static string Digest(string s){using(var h=SHA256.Create())return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(s)));}
 static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 static string Clean(string s){
  foreach(char c in Path.GetInvalidFileNameChars())s=s.Replace(c,'_');
  s=s.Trim().TrimEnd('.',' ');
  if(s.Length==0)s="indirme.bin";
  if(Regex.IsMatch(s,@"^(CON|AUX|PRN|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))s="_"+s;
  return s.Length>140?s.Substring(0,140).TrimEnd('.',' '):s;
 }
 HttpWebRequest Request(long a,long b){
  Token.ThrowIfCancellationRequested();
  var q=(HttpWebRequest)WebRequest.Create(url);
  q.UserAgent="NoroliverDownloadManager/2.0 (Windows)"; q.Timeout=25000;q.ReadWriteTimeout=30000;
  q.ServicePoint.ConnectionLimit=64;q.ServicePoint.ReceiveBufferSize=2097152;
  q.Headers["Accept-Encoding"]="identity";
  if(b>=0){q.AddRange(a,b);if(validator!=null)q.Headers["If-Range"]=validator;}
  return q;
 }
 string Stamp(HttpWebResponse r){
  var e=r.Headers["ETag"];
  return e!=null && e.StartsWith("\"")?e:r.Headers["Last-Modified"];
 }
 void Probe(){
  var q=Request(0,0);
  using(Token.Register(q.Abort))
  using(var r=(HttpWebResponse)q.GetResponse()){
   var m=Regex.Match(r.Headers["Content-Range"]??"",@"^bytes 0-0/(\d+)$",RegexOptions.IgnoreCase);
   ranged=(int)r.StatusCode==206 && m.Success;
   if(!ranged && (int)r.StatusCode!=200)throw new Exception("Sunucunun aralık yanıtı geçersiz.");
   Total=ranged?long.Parse(m.Groups[1].Value):r.ContentLength;
   validator=Stamp(r);
   string n=Uri.UnescapeDataString(r.ResponseUri.Segments.Last().TrimEnd('/'));
   var cd=r.Headers["Content-Disposition"];
   if(cd!=null){
    var f=Regex.Match(cd,@"filename\*=UTF-8''([^;]+)",RegexOptions.IgnoreCase);
    if(f.Success)n=Uri.UnescapeDataString(f.Groups[1].Value);
    else try{var x=new System.Net.Mime.ContentDisposition(cd);if(!String.IsNullOrEmpty(x.FileName))n=x.FileName;}catch(FormatException){}
   }
   Name=Clean(n);
   if((r.ContentType??"").StartsWith("text/html",StringComparison.OrdinalIgnoreCase) && !Name.EndsWith(".html",StringComparison.OrdinalIgnoreCase) && !Name.EndsWith(".htm",StringComparison.OrdinalIgnoreCase))throw new Exception("Sunucu dosya yerine web sayfası gönderdi. Doğrudan indirme bağlantısı kullanın.");
  }
 }
 string Part(int i){return Path.Combine(dir,i+".part");}
 long Edge(int i){return Total<0?0:Total/Count*i+Math.Min((long)i,Total%Count);}
 void Fetch(int i){
  long start=Edge(i),end=Edge(i+1),len=Total<0?-1:end-start;
  var buffer=new byte[131072];
  using(var file=new FileStream(Part(i),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,131072)){
   if(!ranged||validator==null||file.Length>len)file.SetLength(0);
   file.Position=file.Length;
   Interlocked.Add(ref Bytes,file.Length);
   if(file.Length==len)return;
   for(int attempt=0;;attempt++){
    Token.ThrowIfCancellationRequested();
    try{
     if(attempt>0&&(!ranged||validator==null)){Interlocked.Add(ref Bytes,-file.Position);file.SetLength(0);file.Position=0;}
     long from=start+file.Position;
     var q=Request(from,ranged?end-1:-1);
     Interlocked.Increment(ref Active);
     try{
      using(Token.Register(q.Abort))
      using(var r=(HttpWebResponse)q.GetResponse())
      using(var input=r.GetResponseStream()){
       if(ranged && ((int)r.StatusCode!=206||!String.Equals(r.Headers["Content-Range"],"bytes "+from+"-"+(end-1)+"/"+Total,StringComparison.OrdinalIgnoreCase)))throw new Exception("Sunucu istenen parçayı göndermedi. Bağlantıyı yenileyin.");
       if(!ranged && (int)r.StatusCode!=200)throw new Exception("Beklenmeyen sunucu yanıtı.");
       if(validator!=null && Stamp(r)!=null && validator!=Stamp(r))throw new Exception("Kaynak dosya değişti. Yeniden başlatın.");
       if(len>=0&&r.ContentLength>=0&&r.ContentLength!=len-file.Position)throw new Exception("Dosya boyutu değişti.");
       int n;
       while((n=input.Read(buffer,0,buffer.Length))>0){
        Token.ThrowIfCancellationRequested();
        if(len>=0&&file.Position+n>len)throw new Exception("Parça boyutu uyuşmuyor.");
        Traffic.Wait(n,Token);file.Write(buffer,0,n);Interlocked.Add(ref Bytes,n);
       }
       if(len>=0&&file.Position!=len)throw new EndOfStreamException("Aktarım erken sonlandı.");
       return;
      }
     }finally{Interlocked.Decrement(ref Active);}
    }catch(Exception e){
     var w=e as WebException;
     if(w!=null&&w.Response!=null)w.Response.Close();
     if(attempt>=3||(!(e is WebException)&&!(e is IOException)))throw;
     Token.WaitHandle.WaitOne(900<<attempt);
    }
   }
  }
 }
 public void Run(string address,string folder,int max){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;ServicePointManager.DefaultConnectionLimit=64;
  Uri u;
  if(Uri.TryCreate(address,UriKind.Absolute,out u)&&IsTorrent(u)){Torrent(u,folder);return;}if(!Uri.TryCreate(address,UriKind.Absolute,out u)||(u.Scheme!="http"&&u.Scheme!="https")||u.UserInfo!="")throw new Exception("Geçerli bir HTTP veya HTTPS bağlantısı girin.");
  url=u.AbsoluteUri;
  Directory.CreateDirectory(folder);
  Probe();if(Expected>0&&Expected!=Total)throw new Exception("Chrome ile sunucu boyutu uyuşmuyor.");
  Count=ranged?Math.Max(1,(int)Math.Min(max,Total/524288)):1;
  dir=Path.Combine(folder,".ndm-"+Digest(url+"\n"+validator+"\n"+Total+"\n"+Count).Substring(0,24));
  Directory.CreateDirectory(dir);
  using(var gate=new FileStream(Path.Combine(dir,"lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
   State=ranged?(validator==null?"İndiriliyor • kalıcı devam yok":"İndiriliyor"):"Tek akış • sunucu aralık desteklemiyor";
   Exception error=null;
   var tasks=Enumerable.Range(0,Count).Select(i=>Task.Factory.StartNew(()=>{
    try{Fetch(i);}catch(Exception e){if(!Token.IsCancellationRequested&&Interlocked.CompareExchange(ref error,e,null)==null)Stop.Cancel();}
   },TaskCreationOptions.LongRunning)).ToArray();
   Task.WaitAll(tasks);
   if(error!=null)throw error;
   Token.ThrowIfCancellationRequested();
   State="Birleştiriliyor • SHA-256 hesaplanıyor";
   var tmp=Path.Combine(dir,"result.tmp");
   try{
    using(var sha=SHA256.Create())
    using(var target=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None,262144)){
     var buf=new byte[262144];
     for(int i=0;i<Count;i++)using(var part=File.OpenRead(Part(i))){
      int n;while((n=part.Read(buf,0,buf.Length))>0){
       Token.ThrowIfCancellationRequested();
       target.Write(buf,0,n);sha.TransformBlock(buf,0,n,null,0);
      }
     }
     if(Total>=0&&target.Length!=Total)throw new Exception("Dosya boyutu doğrulanamadı.");
     sha.TransformFinalBlock(buf,0,0);Hash=Hex(sha.Hash);
    }
    Token.ThrowIfCancellationRequested();
    string path=Path.Combine(folder,Name);
    for(int k=1;File.Exists(path)||Directory.Exists(path);k++)path=Path.Combine(folder,Path.GetFileNameWithoutExtension(Name)+" ("+k+")"+Path.GetExtension(Name));
    lock(typeof(Motor)){if(File.Exists(path))path=Path.Combine(folder,Guid.NewGuid().ToString("N").Substring(0,6)+"-"+Name);Mark(tmp);File.Move(tmp,path);}Output=path;Name=Path.GetFileName(path);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  State="Tamamlandı";
  try{for(int i=0;i<Count;i++)File.Delete(Part(i));File.Delete(Path.Combine(dir,"lock"));Directory.Delete(dir);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}









