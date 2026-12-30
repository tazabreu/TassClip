using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Collections.Generic;

partial class TassClip {
 const int Limit=65536;
 static UTF8Encoding utf=new UTF8Encoding(false,true);
 static volatile string key;
 static volatile bool paused, allowRead;
 static string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TassClip","key.bin");
 static byte[] appIcon;

 static HistoryWindow history;
 static EventWaitHandle activate;
 static string mock;
 static bool test;
 const string PausedText="O TassClip est\u00e1 pausado no PC.";
 const string ManifestJson="{\"name\":\"TassClip\",\"short_name\":\"TassClip\",\"start_url\":\"/\",\"display\":\"standalone\",\"background_color\":\"#100e15\",\"theme_color\":\"#100e15\",\"icons\":[{\"src\":\"/icon.png\",\"sizes\":\"192x192\",\"type\":\"image/png\"}]}";
 static long lastSeen;
 static NotifyIcon tray;
 static ToolStripMenuItem pauseItem,readItem;
 internal static bool Paused{get{return paused;}}
 internal static DateTime LastSeen{get{return new DateTime(Interlocked.Read(ref lastSeen),DateTimeKind.Utc);}}
 internal static void SetPaused(bool on){if(pauseItem!=null)pauseItem.Checked=on;}
 internal static void SetRead(bool on){allowRead=on;if(readItem!=null)readItem.Checked=on;}
 internal static void Notify(string text){
   if(tray!=null)tray.ShowBalloonTip(3000,"TassClip",text.Length>200?text.Substring(0,200):text,ToolTipIcon.Info);
 }
 static byte[] GetAppIcon(){
   if(appIcon!=null)return appIcon;
   using(var ico=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
   using(var bmp=new Bitmap(192,192))
   using(var g=Graphics.FromImage(bmp))
   using(var ms=new MemoryStream()){
     g.Clear(Color.FromArgb(16,14,21));
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
     if(ico!=null)using(var raw=ico.ToBitmap())g.DrawImage(raw,24,24,144,144);
     bmp.Save(ms,ImageFormat.Png);
     return appIcon=ms.ToArray();
   }
 }
 static void Rotate(){
   Cancel();
   byte[] b=new byte[16];
   using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(b);
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllBytes(path,ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));
   key=BitConverter.ToString(b).Replace("-","");
 }
 internal static void ShowKey(){
   using(var f=new Form{Text="TassClip | "+Environment.MachineName,ClientSize=new Size(430,155),StartPosition=FormStartPosition.CenterScreen}){
     f.Controls.Add(new Label{Text="Chave privada deste PC para os Atalhos do iPhone",Left=15,Top=15,AutoSize=true});
     f.Controls.Add(new TextBox{ReadOnly=true,Text=key,Left=15,Top=45,Width=395,Font=new Font("Consolas",13)});
     f.Controls.Add(new Label{Left=15,Top=86,Width=400,Height=65,Text="Use com o endere\u00e7o HTTPS do Tailscale Serve seguido de /clip.\nQuem tem esta chave e est\u00e1 na sua rede pode enviar texto ao PC. N\u00e3o compartilhe."});
     f.ShowDialog();
   }
 }
 static void Shot(Form form,string folder,string name){
   using(var bmp=new Bitmap(form.Width,form.Height)){
     form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));
     if(folder!=null)bmp.Save(Path.Combine(folder,name+".png"));
   }
 }
 static void Smoke(string folder){
   const string site="pc.example.ts.net:8443";
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   Action<string,LinkState> expect=(text,state)=>{
     var got=Tailscale.Read("pc.example.ts.net",(Dictionary<string,object>)json.DeserializeObject(text)).State;
     if(got!=state)throw new Exception("Serve "+text+" => "+got);
   };
   string web="\"Web\":{\""+site+"\":{\"Handlers\":{\"/\":{\"Proxy\":\"http://127.0.0.1:PORT\"}}}}";
   expect("{}",LinkState.Off);
   expect("{"+web.Replace("PORT","49361")+"}",LinkState.Ready);
   expect("{"+web.Replace("PORT","3000")+"}",LinkState.Busy);
   expect("{\"TCP\":{\"8443\":{\"TCPForward\":\"x\"}}}",LinkState.Busy);
   expect("{"+web.Replace("PORT","49361")+",\"AllowFunnel\":{\""+site+"\":true}}",LinkState.Public);
   using(var form=new HistoryWindow(()=>{})){form.Show();Shot(form,folder,"vazio");form.CheckHistory();Shot(form,folder,"historico");}
   foreach(LinkState state in Enum.GetValues(typeof(LinkState))){
     var link=new Link{State=state,Address="https://"+site};
     using(var form=new PairWindow(()=>link)){form.Show();form.Apply(link);Shot(form,folder,"parear-"+state);}
   }
 }
 [STAThread] static int Main(string[] args){
   if((args.Length>0 && args[0]=="--install")||Path.GetFileName(Application.ExecutablePath).Equals("TassClip-Setup.exe",StringComparison.OrdinalIgnoreCase))return Setup.Install();
   if(args.Length>0 && args[0]=="--portable")path=Path.Combine(Application.StartupPath,".local","key.bin");
   test=args.Length>0 && args[0]=="--test";
   if(!test){
     Application.EnableVisualStyles();
     if(args.Length>0 && args[0]=="--smoke"){
       try{Smoke(args.Length>1?args[1]:null);}catch(Exception error){File.WriteAllText("smoke.log",error.ToString());return 1;
       }
       return 0;
     }
     bool first;
     activate=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\TassClip.Open",out first);
     if(!first){activate.Set();return 0;}
   }
   var listener=new TcpListener(IPAddress.Loopback,test?49362:49361);
   try{
     listener.ExclusiveAddressUse=true;
     listener.Start(8);
     if(test){key="fixture";ticket="pair-test";expires=DateTime.UtcNow.AddMinutes(1);}
     else {
       if(!File.Exists(path))Rotate();
       else key=BitConverter.ToString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)).Replace("-","");
     }
     if(!test){
       history=new HistoryWindow(Pair);
       var handle=history.Handle;
       ThreadPool.RegisterWaitForSingleObject(activate,(state,timedOut)=>history.BeginInvoke(new Action(history.OpenWindow)),null,-1,false);
     }
     var worker=new Thread(delegate(){
       while(true){
         try{using(var c=listener.AcceptTcpClient()){
           c.ReceiveTimeout=c.SendTimeout=10000;
           Serve(c.GetStream());
         }}catch(SocketException){return;}catch(Exception){}
       }
     });
     worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
     if(test){Thread.Sleep(args.Length>1?int.Parse(args[1])*1000:30000);return 0;}
     var menu=new ContextMenuStrip();
     menu.Items.Add("Abrir\tCtrl+Alt+C",null,(s,e)=>history.OpenWindow());
     menu.Items.Add("Enviar clipboard ao celular\tCtrl+Shift+V",null,(s,e)=>history.SendClipboard());
     menu.Items.Add("Parear celular",null,(s,e)=>Pair());
     menu.Items.Add(new ToolStripSeparator());
     pauseItem=new ToolStripMenuItem("Pausar"){CheckOnClick=true};
     pauseItem.CheckedChanged+=(s,e)=>{paused=pauseItem.Checked;if(paused)Cancel();history.RefreshStatus();};menu.Items.Add(pauseItem);
     readItem=new ToolStripMenuItem("Celular pode ler o clipboard"){CheckOnClick=true};
     readItem.CheckedChanged+=(s,e)=>{allowRead=readItem.Checked;history.ShowRead(allowRead);};menu.Items.Add(readItem);
     menu.Items.Add(new ToolStripSeparator());
     menu.Items.Add("Desconectar todos os celulares",null,(s,e)=>{
       if(MessageBox.Show("Todos os celulares e atalhos precisar\u00e3o parear de novo. Continuar?","TassClip",MessageBoxButtons.YesNo)==DialogResult.Yes){Rotate();Pair();}
     });
     menu.Items.Add("Ver vers\u00f5es no GitHub",null,(s,e)=>Setup.Open());
     Setup.Check(history);
     menu.Items.Add("Sair",null,(s,e)=>Application.Exit());
     using(var icon=new NotifyIcon{Icon=history.Icon,Text="TassClip",ContextMenuStrip=menu,Visible=true}){
       tray=icon;
       icon.BalloonTipClicked+=(s,e)=>history.OpenWindow();
       icon.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)history.OpenWindow();};
       if(args.Length==0 || args[0]!="--tray")history.OpenWindow();
       if(args.Length>0 && args[0]=="--setup") Pair();
       Application.Run();
       tray=null;history.Dispose();
     }
     return 0;
   }catch(Exception e){if(!test)MessageBox.Show(e.Message,"TassClip");return 1;}
   finally{listener.Stop();}
 }
 static void Reply(Stream s,int code,string text){
   var b=utf.GetBytes(text);
   var h=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+(code==200?" OK":" Error")+"\r\nConnection: close\r\nCache-Control: no-store\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: "+b.Length+"\r\n\r\n");
   s.Write(h,0,h.Length);s.Write(b,0,b.Length);
 }
 static void Serve(Stream s){
   var h=new StringBuilder();int tail=0;
   while(tail!=0x0d0a0d0a){
     int v=s.ReadByte();if(v<0||v>127||h.Length>=16384)return;
     h.Append((char)v);tail=(tail<<8)|v;
   }
   var lines=h.ToString().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
   var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   for(int i=1;i<lines.Length;i++){
     int k=lines[i].IndexOf(':');if(k<1)return;
     headers[lines[i].Substring(0,k)]=lines[i].Substring(k+1).Trim();
   }
   if(lines[0]=="GET / HTTP/1.1"||lines[0].StartsWith("GET /?",StringComparison.Ordinal)){
     using(var page=typeof(TassClip).Assembly.GetManifestResourceStream("Mobile.html"))
     using(var buffer=new MemoryStream()){page.CopyTo(buffer);Send(s,"text/html; charset=utf-8",buffer.ToArray());}
     return;
   }
   if(lines[0]=="GET /manifest.json HTTP/1.1"){
     Send(s,"application/manifest+json; charset=utf-8",utf.GetBytes(ManifestJson));return;
   }
   if(lines[0]=="GET /icon.png HTTP/1.1"||lines[0]=="GET /apple-touch-icon.png HTTP/1.1"){
     Send(s,"image/png",GetAppIcon());return;
   }
   string auth;
   if(lines[0]=="POST /pair HTTP/1.1"){
     bool valid=false;
     lock(gate){
       if(!paused && ticket!=null && DateTime.UtcNow<expires && headers.TryGetValue("Authorization",out auth) && auth=="Bearer "+ticket){
         ticket=null;valid=true;pairings++;
       }
     }
     Reply(s,valid?200:401,valid?key:"QR inválido ou expirado");return;
   }
   if(!headers.TryGetValue("Authorization",out auth)||auth!="Bearer "+key){Reply(s,401,"Chave inválida");return;}
   Interlocked.Exchange(ref lastSeen,DateTime.UtcNow.Ticks);
   if(paused){Reply(s,403,PausedText);return;}
   if(lines[0]=="GET /status HTTP/1.1"){Reply(s,200,"OK");return;}
   if(lines[0]=="GET /inbox HTTP/1.1"){Inbox(s);return;}
   if(lines[0]=="POST /file HTTP/1.1"||lines[0]=="GET /file HTTP/1.1"){
      FileRequest(s,lines[0].StartsWith("POST"),headers,auth);return;
   }
   bool write=lines[0]=="POST /clip HTTP/1.1";
   if(!write&&lines[0]!="GET /clip HTTP/1.1"){Reply(s,404,"Rota inválida");return;}
   string value=null;
   if(write){
     int n;string len;
     if(headers.ContainsKey("Transfer-Encoding")||!headers.TryGetValue("Content-Length",out len)||!int.TryParse(len,out n)||n<1||n>Limit*2){Reply(s,413,"Tamanho inválido");return;}
     byte[] b=new byte[n];
     for(int i=0;i<n;){int m=s.Read(b,i,n-i);if(m==0)return;i+=m;}
     if(n>Limit){Reply(s,413,"Tamanho inválido");return;}try{value=utf.GetString(b).TrimStart('\uFEFF');}catch(DecoderFallbackException){Reply(s,400,"UTF-8 inválido");return;}
     if(value.Length==0||value.Contains("\0")){Reply(s,400,"Texto inválido");return;}
   }
   if(paused||auth!="Bearer "+key||(!write&&!allowRead&&!test)){Reply(s,403,"O PC n\u00e3o liberou a leitura. No PC, clique em Enviar clipboard.");return;}
   try{
     if(test){if(write)mock=value;else value=mock;}
     else if(write)Clipboard.SetText(value);
     else value=Clipboard.GetText();
   }catch(Exception){Reply(s,503,"Clipboard ocupado");return;}
   if(!write&&(String.IsNullOrEmpty(value)||utf.GetByteCount(value)>Limit)){Reply(s,422,"Texto indisponível");return;}
   Reply(s,200,write?"OK":value);
   if(!test)history.BeginInvoke(new Action(()=>{history.Record(write,value);if(write)Notify("Texto recebido. Cole com Ctrl+V.");}));
 }
}
