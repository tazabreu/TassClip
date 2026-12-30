using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

sealed class Parcel {
    public const int Max=20971520;
    public readonly string Name;
    public readonly byte[] Data;
    public Parcel(string name,byte[] data){
        Name=Regex.Replace(name,@"[^\p{L}\p{N} _.-]","_").Trim(' ','.');
        if(Name.Length==0||Name.Length>150)Name="arquivo.bin";
        Data=data;
    }
    public void Save(){
        using(var d=new SaveFileDialog{FileName=Name}){
            if(d.ShowDialog()==DialogResult.OK)File.WriteAllBytes(d.FileName,Data);
        }
    }
}
partial class TassClip {
    static readonly object gate=new object();
    static Parcel outgoing;
    static DateTime until,expires;
    static string ticket;
    internal static void Share(Parcel item){
        lock(gate){outgoing=item;until=DateTime.UtcNow.AddMinutes(5);}
    }
    internal static void Cancel(){
        lock(gate){outgoing=null;ticket=null;}
    }
    static string Issue(){
        var b=new byte[16];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
        lock(gate){
            expires=DateTime.UtcNow.AddMinutes(2);
            return ticket=BitConverter.ToString(b).Replace("-","");
        }
    }
    static void Pair(){
        using(var f=new Form{Text="TassClip • Parear iPhone",ClientSize=new Size(480,560),StartPosition=FormStartPosition.CenterScreen,BackColor=Color.FromArgb(20,18,25),ForeColor=Color.White,Font=new Font("Segoe UI",10)}){
            var url=new TextBox{Left=20,Top=61,Width=440};
            var info=new Label{Left=20,Top=15,Width=440,Height=45,Text="Cole o endereço HTTPS deste PC exibido por tailscale serve status. Confira antes de gerar o QR."};
            var go=new Button{Left=20,Top=100,Width=440,Height=36,Text="Gerar QR de uso único",BackColor=Color.Plum,ForeColor=Color.Black};
            var image=new PictureBox{Left=93,Top=148,Width=294,Height=294};
            var help=new Label{Left=20,Top=450,Width=440,Height=54,Text="Conecte os dois aparelhos ao Tailscale e ative o Serve conforme o guia."};
            var manual=new Button{Left=20,Top=510,Width=440,Height=34,Text="Ver chave para Atalhos",ForeColor=Color.Black,BackColor=Color.LightGray};
            manual.Click+=(s,e)=>Show();
            go.Click+=(s,e)=>{
                var address=url.Text.Trim().TrimEnd('/');
                if(!Regex.IsMatch(address,@"\Ahttps://[a-z0-9-]+\.[a-z0-9.-]+\.ts\.net:8443\z",RegexOptions.IgnoreCase)||address.Length>100){
                    help.Text="Informe https://nome-do-pc.sua-rede.ts.net:8443 (máx. 100 caracteres).";return;
                }
                if(image.Image!=null)image.Image.Dispose();
                image.Image=PairCode.Render(address+"/#"+Issue());
                help.Text="Escaneie com a câmera e abra no Safari. O QR expira em 2 minutos ou ao fechar esta janela. Não compartilhe.";
            };
            f.Controls.AddRange(new Control[]{url,info,go,image,help,manual});
            f.ShowDialog();
            lock(gate)ticket=null;
            if(image.Image!=null)image.Image.Dispose();
        }
    }
    static void Send(Stream s,string type,byte[] data,string extra=""){
        byte[] h=utf.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'\r\nConnection: close\r\nContent-Type: "+type+"\r\n"+extra+"Content-Length: "+data.Length+"\r\n\r\n");
        s.Write(h,0,h.Length);s.Write(data,0,data.Length);
    }
    static void FileRequest(Stream s,bool post,System.Collections.Generic.Dictionary<string,string> headers,string auth){
        Parcel item;
        if(post){
            string len,name;int size;
            if(!headers.TryGetValue("Content-Length",out len)||!int.TryParse(len,out size)||size<1||size>Parcel.Max||headers.ContainsKey("Transfer-Encoding")){Reply(s,413,"Máximo de 20 MiB.");return;}
            if(!headers.TryGetValue("X-Name",out name))name="arquivo.bin";
            byte[] data=new byte[size];
            for(int i=0;i<size;){int n=s.Read(data,i,size-i);if(n==0)return;i+=n;}
            if(paused||auth!="Bearer "+key){Reply(s,403,"Pausado");return;}
            item=new Parcel(Uri.UnescapeDataString(name),data);
            if(test)Share(item);
            else history.Invoke(new Action(()=>history.Record(true,item.Name,item)));
            Reply(s,200,"OK");
        }else{
            lock(gate){item=until>DateTime.UtcNow?outgoing:null;outgoing=null;}
            if(item==null){Reply(s,404,"Selecione um arquivo no PC primeiro.");return;}
            Send(s,"application/octet-stream",item.Data,"X-Name: "+Uri.EscapeDataString(item.Name)+"\r\n");
            if(!test)history.BeginInvoke(new Action(()=>history.Record(false,item.Name,item)));
        }
    }
}
