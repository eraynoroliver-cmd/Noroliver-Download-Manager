using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Xml.Serialization;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("Noroliver Download Manager")]
[assembly:AssemblyProduct("Noroliver Download Manager")]
[assembly:AssemblyVersion("2.0.0.0")]
class Traffic{
 public static volatile int Cap;
 public static long Total;
 static Stopwatch sw=Stopwatch.StartNew();
 static double next;
 public static void Wait(int n,CancellationToken token){
  int delay=0;
  lock(sw){int c=Cap;if(c>0){double now=sw.Elapsed.TotalMilliseconds;next=Math.Max(next,now)+n*1000.0/(1024*c);delay=(int)(next-now);}}
  if(delay>0&&token.WaitHandle.WaitOne(delay))token.ThrowIfCancellationRequested();
  Interlocked.Add(ref Total,n);
 }
 public static void Set(int n){lock(sw){Cap=n;next=0;}}
}
public class Library{
 public string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
 public int Limit=8,Parallel=3,Cap=0;
 public ObservableCollection<Entry> Items=new ObservableCollection<Entry>();
}
public class Entry:INotifyPropertyChanged{
 public string Url,Folder,FileName,Output="",Hash="",Error="",Stage="Kuyrukta";
 public int Limit;
 public long Expected; public long Size=-1,Bytes;
 public DateTime At;
 [XmlIgnore] public Motor M;
 [XmlIgnore] public bool Pausing;
 [XmlIgnore] public double Rate;
 [XmlIgnore] public long Sample;
 public string Name{get{return FileName;}}
 public string Ext{get{string s=Path.GetExtension(Name).Trim('.').ToUpperInvariant();return s.Length==0||s.Length>6?"DOSYA":s;}}
 public string Type{get{if(Motor.IsTorrent(new Uri(Url)))return "Torrent";string k=" "+Ext+" ";return " MP4 MOV MKV AVI WEBM M4V ".Contains(k)?"Video":" FLAC WAV MP3 M4A OGG AAC ".Contains(k)?"Müzik":" PNG JPG JPEG GIF WEBP SVG ".Contains(k)?"Görsel":" ZIP RAR 7Z GZ TAR ISO ".Contains(k)?"Arşiv":" EXE MSI MSIX APK ".Contains(k)?"Program":" DOCX TXT XLSX PDF PPTX CSV ".Contains(k)?"Belge":"Diğer";}}
 public string Status{get{return Pausing?"Durduruluyor":M!=null&&M.State.StartsWith("Birle")?"Birleştiriliyor":Stage;}}
 public string Color{get{return Stage=="Hata"?"#FF9785":Stage=="Tamamlandı"?"#56E9BD":Stage=="İndiriliyor"?"#77C7FF":"#C0CADF";}}
 public string Tip{get{return Error!=""?Error:M!=null?M.State+"  •  "+M.Active+" / "+M.Count+" bağlantı":Output!=""?Output:Folder;}}
 public string Info{get{return Stage=="Planlandı"?At.ToString("dd.MM HH:mm"):M!=null?M.Active+" / "+M.Count+" bağlantı":new Uri(Url).Host;}}
 public double Percent{get{return Stage=="Tamamlandı"?100:Size<=0?0:Math.Min(100,Bytes*100.0/Size);}}
 public static string F(double n){if(n<0)return "?";string[] u={"B","KB","MB","GB","TB"};int i=0;while(n>=1024&&i<4){i++;n/=1024;}return n.ToString(n>=100?"0":"0.#")+" "+u[i];}
 public string Description{get{return F(Bytes)+" / "+F(Size)+"   ·   %"+Percent.ToString("0.#");}}
 public string Speed{get{return Rate>0?F(Rate)+"/s":"—";}}
 public string Eta{get{if(Rate<=0||Size<=Bytes)return "";var d=TimeSpan.FromSeconds(Math.Min(8640000,(Size-Bytes)/Rate));return d.ToString(d.TotalDays>=1?@"d\.hh\:mm\:ss":@"hh\:mm\:ss");}}
 public event PropertyChangedEventHandler PropertyChanged;
 public void Update(){if(PropertyChanged!=null)PropertyChanged(this,new PropertyChangedEventArgs(""));}
}
partial class Ndm{
 Library lib=new Library();
 Window w;ListBox jobs,nav;TextBox search,links,folder,when;Grid overlay;
 string[] filters={"Tüm indirmeler","İndiriliyor","Kuyrukta","Planlandı","Duraklatıldı","Tamamlandı","Hata"};
 string cat="Tüm türler";
 string db=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Noroliver","library.bin");
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
 Stopwatch time=Stopwatch.StartNew();long sample;double[] graph=new double[70];bool closing,readOnly;
 T Get<T>(string name)where T:class{return w.FindName(name) as T;}
 Button B(string n){return Get<Button>(n);}
 void Text(string n,string v){var t=Get<TextBlock>(n);t.Text=v;t.ToolTip=v;}
 void Load(){
  if(!File.Exists(db))return;
  try{using(var input=new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(db),null,DataProtectionScope.CurrentUser)))lib=(Library)new XmlSerializer(typeof(Library)).Deserialize(input);
   foreach(var x in lib.Items)if(x.Stage=="İndiriliyor")x.Stage="Duraklatıldı";
  }catch(Exception){readOnly=true;MessageBox.Show("Kayıt okunamadı. Mevcut geçmiş korunacak, bu oturum kaydedilmeyecek.");}
 }
 void Save(){
  if(readOnly)return;
  try{Directory.CreateDirectory(Path.GetDirectoryName(db));
   using(var o=new MemoryStream()){new XmlSerializer(typeof(Library)).Serialize(o,lib);
    File.WriteAllBytes(db+".new",ProtectedData.Protect(o.ToArray(),null,DataProtectionScope.CurrentUser));}
   if(File.Exists(db))File.Replace(db+".new",db,null);else File.Move(db+".new",db);
  }catch(Exception e){readOnly=true;MessageBox.Show("Kuyruk kaydedilemedi. "+e.Message);}
 }
 Entry[] Selected(){return jobs.SelectedItems.Cast<Entry>().ToArray();}
 void Detail(){
  var a=Selected();var x=a.FirstOrDefault();
  Text("Detail",a.Length>1?a.Length+" dosya seçildi":x==null?"Bağlantı eklemek için Ctrl + N":x.Tip);
  B("Play").IsEnabled=a.Any(t=>t.M==null&&t.Stage!="Tamamlandı");
  B("Pause").IsEnabled=a.Any(t=>t.M!=null||t.Stage=="Kuyrukta"||t.Stage=="Planlandı");
  B("Show").IsEnabled=x!=null;
 }
 bool Match(object item){var x=(Entry)item;return (nav.SelectedIndex<=0||x.Stage==filters[nav.SelectedIndex])&&(cat=="Tüm türler"||cat==x.Type)&&(x.Name+" "+new Uri(x.Url).Host).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;}
 void Refresh(){
  var selected=Selected();CollectionViewSource.GetDefaultView(jobs.ItemsSource).Refresh();
  foreach(var x in selected)if(jobs.Items.Contains(x)&&!jobs.SelectedItems.Contains(x))jobs.SelectedItems.Add(x);
  for(int i=0;i<filters.Length;i++){var f=filters[i];((ListBoxItem)nav.Items[i]).Content=f+"    "+lib.Items.Count(x=>i==0||x.Stage==f);}
  Text("TitleText",filters[Math.Max(0,nav.SelectedIndex)]);
  Get<StackPanel>("Empty").Visibility=jobs.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  Text("EmptyTitle",lib.Items.Count==0?"İlk indirmeni ekle":"Bu görünümde dosya yok");
  Text("Summary",jobs.Items.Count+" dosya   ·   "+lib.Items.Count(x=>x.Stage=="Tamamlandı")+" tamamlandı   ·   "+lib.Items.Count(x=>x.Stage=="Kuyrukta")+" sırada");
  Text("Running",lib.Items.Count(x=>x.M!=null)+" / "+lib.Parallel);Detail();
 }
 void Tick(){
  double dt=Math.Max(.001,time.Elapsed.TotalSeconds);time.Restart();
  long bytes=Interlocked.Read(ref Traffic.Total);double speed=(bytes-sample)/dt;sample=bytes;
  Text("Speed",Entry.F(speed)+"/s");Text("Session",Entry.F(bytes));
  Array.Copy(graph,1,graph,0,graph.Length-1);graph[graph.Length-1]=speed;
  var c=Get<Canvas>("Graph");double h=Math.Max(1,c.ActualHeight-3),width=c.ActualWidth,peak=Math.Max(1,graph.Max());
  var pts=new PointCollection();for(int i=0;i<graph.Length;i++)pts.Add(new Point(width*i/(graph.Length-1),h-graph[i]*(h-2)/peak));
  Get<System.Windows.Shapes.Polyline>("Line").Points=pts;
  var area=pts.Clone();area.Add(new Point(width,h));area.Add(new Point(0,h));Get<System.Windows.Shapes.Polygon>("Area").Points=area;
  bool changed=false;
  foreach(var x in lib.Items){
   if(x.Stage=="Planlandı"&&x.At<=DateTime.Now){x.Stage="Kuyrukta";x.Update();changed=true;}
   if(x.M==null)continue;var m=x.M;
   long b=Interlocked.Read(ref m.Bytes);
   x.Rate=x.Sample<0?0:Math.Max(0,b-x.Sample)/dt;x.Bytes=x.Sample=b;x.Size=m.Total;
   if(m.Name!=""&&x.Name!=m.Name){x.FileName=m.Name;changed=true;}x.Update();
  }
  if(changed){Refresh();Save();}else Detail();Pump();
 }
 void Pump(){
  if(closing)return;
  int free=lib.Parallel-lib.Items.Count(x=>x.M!=null);
  foreach(var x in lib.Items.Where(x=>x.Stage=="Kuyrukta"&&x.M==null).Take(Math.Max(0,free)).ToArray())Start(x);
 }
 async void Start(Entry x){
  var m=x.M=new Motor{Expected=x.Expected};x.Stage="İndiriliyor";x.Sample=-1;x.Error="";x.Update();Refresh();Save();
  try{await Task.Run(()=>m.Run(x.Url,x.Folder,x.Limit));x.Stage="Tamamlandı";x.Output=m.Output;x.Hash=m.Hash;x.FileName=m.Name;x.Size=x.Bytes=m.Bytes;}
  catch(Exception e){x.Stage=x.Pausing?"Duraklatıldı":"Hata";x.Error=x.Pausing?"":e.GetBaseException().Message;if(m.Bytes>0)x.Bytes=m.Bytes;if(m.Total>=0)x.Size=m.Total;}
  x.Pausing=false;x.M=null;x.Rate=0;x.Update();Save();Refresh();
  if(closing){if(lib.Items.All(y=>y.M==null))w.Close();}else Pump();
 }
 void Change(IEnumerable<Entry> items,bool pause){
  foreach(var x in items.ToArray()){
   if(x.Stage=="Tamamlandı")continue;
   if(x.M!=null){if(pause){x.Pausing=true;x.M.Stop.Cancel();}}
   else if(!pause||x.Stage!="Hata"){x.Stage=pause?"Duraklatıldı":"Kuyrukta";x.Error="";}x.Update();
  }
  Save();Refresh();Pump();
 }
 void Menu(Button b,string[] names,Action<string> action){
  var m=new ContextMenu{PlacementTarget=b,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  foreach(var s in names){var i=new MenuItem{Header=s};i.Click+=(a,e)=>action(s);m.Items.Add(i);}
  m.IsOpen=true;
 }
 void Settings(){
  B("Parallel").Content=lib.Parallel+" dosya   ▾";B("Throttle").Content=(lib.Cap==0?"Sınırsız":Entry.F(lib.Cap*1024)+"/s")+"   ▾";B("Limit").Content=lib.Limit+" bağlantı   ▾";Traffic.Set(lib.Cap);
 }
 void Add(string s){
  overlay.Visibility=Visibility.Visible;links.Text=s;folder.Text=lib.Folder;when.Clear();Text("Error","");links.Focus();links.SelectAll();
 }
 void Submit(){
  var lines=links.Text.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(y=>y.Trim()).Where(y=>y!="").Distinct().ToList();
  string path=folder.Text.Trim().Trim('"');
  try{
   if(lines.Count==0)throw new Exception("Bir bağlantı girin.");
   if(!Path.IsPathRooted(path)||path.Length<3||path[1]!=':'||path[2]!='\\')throw new Exception("Yerel bir kayıt klasörü seçin.");
   path=Path.GetFullPath(path);DateTime at=DateTime.MinValue;
   if(when.Text.Trim()!=""){
    if(!DateTime.TryParseExact(when.Text.Trim(),new[]{"H:mm","HH:mm","dd.MM.yyyy HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out at))throw new Exception("Saat biçimini kontrol edin.");
    if(at<=DateTime.Now&&when.Text.Trim().Length<=5)at=at.AddDays(1);
    if(at<=DateTime.Now)throw new Exception("İleri bir tarih seçin.");
   }
   var batch=new List<Entry>();
   foreach(string s in lines){
    Uri u;if(!Uri.TryCreate(s,UriKind.Absolute,out u)||(!Motor.IsTorrent(u)&&u.Scheme!="http"&&u.Scheme!="https")||u.UserInfo!="")throw new Exception("HTTP, HTTPS, magnet veya yerel .torrent dosyası seçin.");
    if(lib.Items.Concat(batch).Any(x=>x.Url==u.AbsoluteUri&&x.Stage!="Tamamlandı"&&String.Equals(x.Folder,path,StringComparison.OrdinalIgnoreCase)))continue;
    if(u.Scheme=="magnet"&&!u.Query.ToLowerInvariant().Contains("xt=urn:btih:"))throw new Exception("BitTorrent v1 magnet bağlantısı gerekli.");string name=Motor.IsTorrent(u)?Motor.TorrentName(u):u.Segments.Last().Trim('/');
    batch.Add(new Entry{Url=u.AbsoluteUri,Folder=path,Limit=lib.Limit,FileName=name==""?u.Host:name,Stage=at==DateTime.MinValue?"Kuyrukta":"Planlandı",At=at});
   }
   if(batch.Count==0)throw new Exception("Bu bağlantı zaten listede. Devam etmek için mevcut kaydı seçin.");
   Directory.CreateDirectory(path);lib.Folder=path;foreach(var x in batch)lib.Items.Add(x);
   overlay.Visibility=Visibility.Collapsed;nav.SelectedIndex=0;search.Clear();cat="Tüm türler";B("Category").Content=cat+"  ▾";Refresh();jobs.SelectedItem=batch[0];Save();Pump();
  }catch(Exception e){Text("Error",e.Message);}
 }
 void Reveal(){
  var x=Selected().FirstOrDefault();if(x==null)return;
  if(Directory.Exists(x.Output))Process.Start("explorer.exe","\""+x.Output+"\"");else if(File.Exists(x.Output))Process.Start("explorer.exe","/select,\""+x.Output+"\"");
  else if(Directory.Exists(x.Folder))Process.Start("explorer.exe","\""+x.Folder+"\"");
  else Text("Detail","Klasör bulunamadı.");
 }
 void Preview(Entry x){
  if(x==null||!File.Exists(x.Output)||(x.Type!="Müzik"&&x.Type!="Video")){MessageBox.Show("Tamamlanmış bir ses veya video dosyası seçin.");return;}
  var panel=new DockPanel{Margin=new Thickness(15)};
  var player=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Volume=.45,Stretch=Stretch.Uniform};
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
  var play=new Button{Content="Oynat"};var pause=new Button{Content="Duraklat"};var reset=new Button{Content="Başa dön"};
  row.Children.Add(play);row.Children.Add(pause);row.Children.Add(reset);
  var volume=new Slider{Minimum=0,Maximum=1,Value=.45,Width=125,VerticalAlignment=VerticalAlignment.Center,ToolTip="Ses"};
  row.Children.Add(volume);DockPanel.SetDock(row,Dock.Bottom);panel.Children.Add(row);
  var label=new TextBlock{Text=x.Name,Margin=new Thickness(2,2,2,14)};DockPanel.SetDock(label,Dock.Top);panel.Children.Add(label);panel.Children.Add(player);
  var viewer=new Window{Owner=w,Width=690,Height=x.Type=="Müzik"?210:485,MinWidth=500,MinHeight=180,Title="NDM  •  Medya önizleme",Background=w.Background,Foreground=w.Foreground,Icon=w.Icon,Resources=w.Resources,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  volume.ValueChanged+=(s,e)=>player.Volume=volume.Value;play.Click+=(s,e)=>player.Play();pause.Click+=(s,e)=>player.Pause();reset.Click+=(s,e)=>{player.Position=TimeSpan.Zero;player.Play();};
  player.MediaFailed+=(s,e)=>label.Text="Windows bu medya biçimini oynatamadı.";
  viewer.Closed+=(s,e)=>player.Close();viewer.Show();player.Source=new Uri(x.Output);player.Play();
 }

 void Actions(){
  string[] cmds={"Tümünü duraklat","Duraklatılanları sürdür","Seçileni öne al","Adresi kopyala","SHA-256 kopyala","Listeden kaldır","Tamamlananları temizle","Medya önizle"};
  Menu(B("More"),cmds,s=>{
   int k=Array.IndexOf(cmds,s);var a=Selected();var x=a.FirstOrDefault();
   if(k==0){Change(lib.Items.Where(z=>z.Stage=="İndiriliyor"||z.Stage=="Kuyrukta"),true);return;}
   if(k==1){Change(lib.Items.Where(z=>z.Stage=="Duraklatıldı"),false);return;}
   if(k==6)a=lib.Items.Where(z=>z.Stage=="Tamamlandı").ToArray();
   if(a.Length==0){MessageBox.Show("İşlem için uygun dosya seçilmedi.");return;}
   if(k==7){Preview(x);return;}if(k==2)lib.Items.Move(lib.Items.IndexOf(x),0);
   if(k==3)Clipboard.SetText(String.Join(Environment.NewLine,a.Select(t=>t.Url)));
   if(k==4){if(x.Hash!="")Clipboard.SetText(x.Hash);else MessageBox.Show("SHA-256 tamamlanan HTTP indirmelerinde kullanılabilir.");}
   if(k>=5){
    if(a.Any(z=>z.M!=null)){MessageBox.Show("Önce indirmeyi duraklatın.");return;}
    if(MessageBox.Show(a.Length+" kayıt listeden kaldırılsın mı? İndirilen dosyalar ve yarım parçalar diskte kalır.","Noroliver",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    foreach(var z in a)lib.Items.Remove(z);
   }
   Refresh();Save();
  });
 }

 void Setup(){
  var asm=Assembly.GetExecutingAssembly();using(var st=asm.GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(st);
  using(var st=asm.GetManifestResourceStream("NDM.ico")){
   var frames=new IconBitmapDecoder(st,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
   w.Icon=frames.OrderByDescending(x=>x.PixelWidth).First();Get<Image>("Logo").Source=Get<Image>("BigLogo").Source=w.Icon;
  }
  nav=Get<ListBox>("Nav");jobs=Get<ListBox>("Jobs");search=Get<TextBox>("Search");links=Get<TextBox>("Links");folder=Get<TextBox>("Folder");when=Get<TextBox>("When");overlay=Get<Grid>("Overlay");
  foreach(var f in filters)nav.Items.Add(new ListBoxItem{Content=f});
  nav.SelectedIndex=0;jobs.ItemsSource=lib.Items;CollectionViewSource.GetDefaultView(lib.Items).Filter=Match;
  nav.SelectionChanged+=(s,e)=>Refresh();search.TextChanged+=(s,e)=>Refresh();jobs.SelectionChanged+=(s,e)=>Detail();
  jobs.MouseDoubleClick+=(s,e)=>Reveal();
  B("Add").Click+=(s,e)=>Add("");B("Paste").Click+=(s,e)=>Add(Clipboard.GetText());B("Submit").Click+=(s,e)=>Submit();B("Back").Click+=(s,e)=>overlay.Visibility=Visibility.Collapsed;
  B("Show").Click+=(s,e)=>Reveal();B("More").Click+=(s,e)=>Actions();B("Play").Click+=(s,e)=>Change(Selected(),false);B("Pause").Click+=(s,e)=>Change(Selected(),true);
  B("Category").Click+=(s,e)=>Menu(B("Category"),new[]{"Tüm türler","Torrent","Arşiv","Program","Video","Müzik","Görsel","Belge","Diğer"},v=>{cat=v;B("Category").Content=v+"  ▾";Refresh();});
  B("Browse").Click+=(s,e)=>{using(var d=new Forms.FolderBrowserDialog{SelectedPath=folder.Text})if(d.ShowDialog()==Forms.DialogResult.OK)folder.Text=d.SelectedPath;};
  B("Parallel").Click+=(s,e)=>Menu(B("Parallel"),new[]{"1","2","3","4","5","6"},v=>{lib.Parallel=int.Parse(v);Settings();Save();Refresh();Pump();});
  B("Limit").Click+=(s,e)=>Menu(B("Limit"),new[]{"1","2","4","8","16","32"},v=>{lib.Limit=int.Parse(v);Settings();});
  B("Throttle").Click+=(s,e)=>{int[] caps={0,512,1024,2048,5120,10240,20480,51200};var labels=caps.Select(z=>z==0?"Sınırsız":Entry.F(z*1024)+"/s").ToArray();Menu(B("Throttle"),labels,v=>{lib.Cap=caps[Array.IndexOf(labels,v)];Settings();Save();});};
  w.PreviewKeyDown+=(s,e)=>{
   if(overlay.IsVisible){if(e.Key==Key.Escape)overlay.Visibility=Visibility.Collapsed;return;}
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.N){Add("");e.Handled=true;}if(e.Key==Key.V&&!search.IsFocused){Add(Clipboard.GetText());e.Handled=true;}
  };
  w.Drop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.UnicodeText))Add((string)e.Data.GetData(DataFormats.UnicodeText));};
  timer.Tick+=(s,e)=>Tick();
  w.Closing+=(s,e)=>{closing=true;timer.Stop();if(lib.Items.Any(z=>z.M!=null)){e.Cancel=true;foreach(var x in lib.Items.Where(z=>z.M!=null)){x.Pausing=true;x.M.Stop.Cancel();}}Save();};
  Settings();Refresh();
 }
 [STAThread] static void Main(string[] args){
  bool first;using(var gate=new Mutex(true,"Local\\NoroliverDownloadManager",out first)){
   if(args.Length>0&&args[0]=="--unregister"){Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(@"Software\Google\Chrome\NativeMessagingHosts\com.noroliver.ndm",false);return;}if(args.Length>0&&args[0]=="--register"){Register();return;}if(!first){if(args.Length>0)return;MessageBox.Show("Noroliver zaten açık.");return;}
   var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.GetBaseException().Message,"Noroliver");e.Handled=true;};var n=new Ndm();n.Load();n.Setup();n.Extras();n.Listen();n.timer.Start();app.Run(n.w);
  }
 }
}







