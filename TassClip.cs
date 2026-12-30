using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Security.Cryptography;
using System.Collections.Generic;

partial class TassClip {
 const int Limit=65536;
 static UTF8Encoding utf=new UTF8Encoding(false,true);
 static volatile string key;
 static volatile bool paused, allowRead;
 static string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TassClip","key.bin");

 static HistoryWindow history;
 static EventWaitHandle activate;
 static string mock;
 static bool test;
 static void Rotate(){
   Cancel();
   byte[] b=new byte[16];
   using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(b);
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllBytes(path,ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));
   key=BitConverter.ToString(b).Replace("-","");
 }
 static void Show(){
   using(var f=new Form{Text="TassClip | "+Environment.MachineName,ClientSize=new Size(430,155),StartPosition=FormStartPosition.CenterScreen}){
     f.Controls.Add(new Label{Text="Chave privada deste PC para os Atalhos do iPhone",Left=15,Top=15,AutoSize=true});
     f.Controls.Add(new TextBox{ReadOnly=true,Text=key,Left=15,Top=45,Width=395,Font=new Font("Consolas",13)});
     f.Controls.Add(new Label{Left=15,Top=86,Width=400,Height=65,Text="Use o endereço HTTPS do Tailscale Serve.\nPara enviar do PC ao iPhone, habilite a leitura no menu da bandeja. Mantenha a chave fora do Drive."});
     f.ShowDialog();
   }
 }
 [STAThread] static int Main(string[] args){
   if((args.Length>0 && args[0]=="--install")||Path.GetFileName(Application.ExecutablePath).Equals("TassClip-Setup.exe",StringComparison.OrdinalIgnoreCase))return Setup.Install();
   if(args.Length>0 && args[0]=="--portable")path=Path.Combine(Application.StartupPath,".local","key.bin");
   test=args.Length>0 && args[0]=="--test";
   if(!test){
     Application.EnableVisualStyles();
     if(args.Length>0 && args[0]=="--smoke"){
       try{using(var form=new HistoryWindow(()=>{})){
         using(var qr=PairCode.Render("https://example.ts.net:8443/#test"))form.CheckHistory();}}catch(Exception error){File.WriteAllText("smoke.log",error.ToString());return 1;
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
           c.ReceiveTimeout=c.SendTimeout=3000;
           Serve(c.GetStream());
         }}catch(SocketException){return;}catch(Exception){}
       }
     });
     worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
     if(test){Thread.Sleep(30000);return 0;}
     var menu=new ContextMenuStrip();
     menu.Items.Add("Histórico",null,(s,e)=>history.OpenWindow());
     menu.Items.Add("Ver chave do iPhone",null,(s,e)=>Show());
     var p=new ToolStripMenuItem("Pausar"){CheckOnClick=true};
     p.CheckedChanged+=(s,e)=>{paused=p.Checked;if(paused)Cancel();};menu.Items.Add(p);
     var r=new ToolStripMenuItem("Permitir leitura pelo iPhone"){CheckOnClick=true};
     r.CheckedChanged+=(s,e)=>allowRead=r.Checked;menu.Items.Add(r);
     menu.Items.Add("Trocar chave",null,(s,e)=>{
       if(MessageBox.Show("Invalidar os atalhos atuais?","TassClip",MessageBoxButtons.YesNo)==DialogResult.Yes){Rotate();Show();}
     });
     menu.Items.Add("Ver versões no GitHub",null,(s,e)=>Setup.Open());
     Setup.Check(history);
     menu.Items.Add("Sair",null,(s,e)=>Application.Exit());
     using(var icon=new NotifyIcon{Icon=history.Icon,Text="TassClip",ContextMenuStrip=menu,Visible=true}){
       icon.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)history.OpenWindow();};
       if(args.Length==0 || args[0]!="--tray")history.OpenWindow();
       if(args.Length>0 && args[0]=="--setup") Pair();
       Application.Run();
       history.Dispose();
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
     headers.Add(lines[i].Substring(0,k),lines[i].Substring(k+1).Trim());
   }
   if(lines[0]=="GET / HTTP/1.1"){
     using(var page=typeof(TassClip).Assembly.GetManifestResourceStream("Mobile.html"))
     using(var buffer=new MemoryStream()){page.CopyTo(buffer);Send(s,"text/html; charset=utf-8",buffer.ToArray());}
     return;
   }
   string auth;
   if(lines[0]=="POST /pair HTTP/1.1"){
     bool valid=false;
     lock(gate){
       if(!paused && ticket!=null && DateTime.UtcNow<expires && headers.TryGetValue("Authorization",out auth) && auth=="Bearer "+ticket){
         ticket=null;valid=true;
       }
     }
     Reply(s,valid?200:401,valid?key:"QR inválido ou expirado");return;
   }
   if(!headers.TryGetValue("Authorization",out auth)||auth!="Bearer "+key){Reply(s,401,"Chave inválida");return;}
   if(paused){Reply(s,403,"Pausado");return;}
   if(lines[0]=="GET /status HTTP/1.1"){Reply(s,200,"OK");return;}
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
   if(paused||auth!="Bearer "+key||(!write&&!allowRead&&!test)){Reply(s,403,"Acesso desativado");return;}
   try{
     if(test){if(write)mock=value;else value=mock;}
     else if(write)Clipboard.SetText(value);
     else value=Clipboard.GetText();
   }catch(Exception){Reply(s,503,"Clipboard ocupado");return;}
   if(!write&&(String.IsNullOrEmpty(value)||utf.GetByteCount(value)>Limit)){Reply(s,422,"Texto indisponível");return;}
   Reply(s,200,write?"OK":value);
   if(!test)history.BeginInvoke(new Action(()=>history.Record(write,value)));
 }
}






