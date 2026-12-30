using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;

sealed class Parcel {
    public const int Max=20971520;
    public readonly string Name;
    public readonly byte[] Data;
    public readonly bool IsText;
    public Parcel(string name,byte[] data,bool isText=false){
        Name=Regex.Replace(name,@"[^\p{L}\p{N} _.-]","_").Trim(' ','.');
        if(Name.Length==0||Name.Length>150)Name="arquivo.bin";
        Data=data;IsText=isText;
    }
    public bool IsPicture{
        get{return !IsText&&Data.Length>3&&((Data[0]==0x89&&Data[1]==0x50&&Data[2]==0x4E&&Data[3]==0x47)||(Data[0]==0xFF&&Data[1]==0xD8&&Data[2]==0xFF));}
    }
    public void Save(){
        using(var d=new SaveFileDialog{FileName=Name}){
            if(d.ShowDialog()==DialogResult.OK)File.WriteAllBytes(d.FileName,Data);
        }
    }
    // Only PNG and JPEG up to 50 megapixels are decoded. Anything else stays a file.
    public bool CopyPicture(){
        if(!IsPicture)return false;
        try{
            using(var stream=new MemoryStream(Data))
            using(var source=Image.FromStream(stream,false,false)){
                if((long)source.Width*source.Height>50000000)return false;
                int turn=1;
                if(Array.IndexOf(source.PropertyIdList,0x0112)>=0)turn=BitConverter.ToUInt16(source.GetPropertyItem(0x0112).Value,0);
                using(var copy=new Bitmap(source)){
                    if(turn==3)copy.RotateFlip(RotateFlipType.Rotate180FlipNone);
                    else if(turn==6)copy.RotateFlip(RotateFlipType.Rotate90FlipNone);
                    else if(turn==8)copy.RotateFlip(RotateFlipType.Rotate270FlipNone);
                    Clipboard.SetDataObject(copy,true);
                }
            }
            return true;
        }catch(Exception){return false;}
    }
}
partial class TassClip {
    static readonly object gate=new object();
    static readonly List<Parcel> outgoing=new List<Parcel>();
    static DateTime until,expires;
    static string ticket;
    static int pairings;
    static PairWindow pairing;

    internal static int Pairings{get{return System.Threading.Volatile.Read(ref pairings);}}
    internal static bool TicketAlive{get{lock(gate)return ticket!=null&&DateTime.UtcNow<expires;}}

    internal static void Share(Parcel item){
        ShareAll(new[]{item});
    }
    internal static void ShareAll(IList<Parcel> items){
        if(items==null||items.Count==0)return;
        lock(gate){
            outgoing.Clear();
            for(int i=0;i<items.Count;i++)outgoing.Add(items[i]);
            until=DateTime.UtcNow.AddMinutes(5);
        }
    }
    internal static Parcel Waiting(out TimeSpan left){
        int count;
        return Waiting(out left,out count);
    }
    internal static Parcel Waiting(out TimeSpan left,out int count){
        lock(gate){
            left=until-DateTime.UtcNow;
            if(left<=TimeSpan.Zero)outgoing.Clear();
            count=outgoing.Count;
            return count>0?outgoing[0]:null;
        }
    }
    internal static void CancelShare(){lock(gate)outgoing.Clear();}
    internal static void CancelPairing(){lock(gate)ticket=null;}
    internal static void Cancel(){
        lock(gate){outgoing.Clear();ticket=null;}
    }
    internal static string Issue(){
        var b=new byte[16];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
        lock(gate){
            expires=DateTime.UtcNow.AddMinutes(2);
            return ticket=BitConverter.ToString(b).Replace("-","");
        }
    }
    static void Pair(){
        if(pairing!=null){pairing.Activate();return;}
        using(pairing=new PairWindow(Tailscale.Check))pairing.ShowDialog();
        pairing=null;
    }
    internal static void Send(Stream s,string type,byte[] data,string extra=""){
        byte[] h=utf.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self' data:; manifest-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'\r\nConnection: close\r\nContent-Type: "+type+"\r\n"+extra+"Content-Length: "+data.Length+"\r\n\r\n");
        s.Write(h,0,h.Length);s.Write(data,0,data.Length);
    }
    static void Inbox(Stream s){
        TimeSpan left;int count;
        var item=Waiting(out left,out count);
        // Name only holds letters, digits, space and "_.-", so it needs no JSON escaping.
        Reply(s,200,item==null?"{}":"{\"kind\":\""+(item.IsText?"text":"file")+"\",\"name\":\""+item.Name+"\",\"size\":"+item.Data.Length+",\"count\":"+count+"}");
    }
    static void FileRequest(Stream s,bool post,System.Collections.Generic.Dictionary<string,string> headers,string auth){
        Parcel item;
        if(post){
            string len,name;int size;
            if(!headers.TryGetValue("Content-Length",out len)||!int.TryParse(len,out size)||size<1||size>Parcel.Max||headers.ContainsKey("Transfer-Encoding")){Reply(s,413,"Máximo de 20 MiB.");return;}
            if(!headers.TryGetValue("X-Name",out name))name="arquivo.bin";
            byte[] data=new byte[size];
            for(int i=0;i<size;){int n=s.Read(data,i,size-i);if(n==0)return;i+=n;}
            if(paused||auth!="Bearer "+key){Reply(s,403,PausedText);return;}
            item=new Parcel(Uri.UnescapeDataString(name),data);
            bool picture=false;
            if(test)Share(item);
            else history.Invoke(new Action(()=>{
                picture=item.CopyPicture();
                history.Record(true,item.Name,item);
                Notify(picture?"Imagem recebida. Cole com Ctrl+V.":"Arquivo recebido: "+item.Name+". Clique para salvar.");
            }));
            Reply(s,200,picture?"Imagem no PC. Cole com Ctrl + V.":"Arquivo no PC. Salve pela janela do TassClip.");
        }else{
            TimeSpan left;int count;
            item=Waiting(out left,out count);
            if(item==null){Reply(s,404,"Nada esperando no PC.");return;}
            Send(s,item.IsText?"text/plain; charset=utf-8":"application/octet-stream",item.Data,"X-Name: "+Uri.EscapeDataString(item.Name)+"\r\n");
            // Cleared only after the bytes went out, so a dropped connection can be retried.
            lock(gate)if(outgoing.Count>0&&outgoing[0]==item)outgoing.RemoveAt(0);
            if(!test)history.BeginInvoke(new Action(()=>{
                history.Record(false,item.IsText?utf.GetString(item.Data):item.Name,item.IsText?null:item);
                history.RefreshStatus();
                Notify("Entregue ao celular.");
            }));
        }
    }
}
