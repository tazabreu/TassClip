using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

sealed class HistoryWindow : Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);
    const int HotSend=1,HotOpen=2,WmHotkey=0x0312;
    const uint ModAlt=1,ModCtrl=2,ModShift=4,ModNoRepeat=0x4000;

    sealed class Entry {
        internal string text;
        internal Parcel file;
        internal bool incoming;
        internal DateTime time = DateTime.Now;
    }
    const string Hint = "Arraste arquivos, use Ctrl+V aqui ou Ctrl+Shift+V em qualquer janela.";
    readonly List<Entry> entries = new List<Entry>();
    readonly ListBox feed = new ListBox();
    readonly TextBox query = new TextBox(), detail = new TextBox();
    readonly PictureBox thumb = new PictureBox();
    readonly Label status = new Label(), banner = new Label(), empty = new Label();
    readonly Button copy, picture, cancel;
    readonly CheckBox read = new CheckBox();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer{Interval=1000};
    readonly Color muted = Color.FromArgb(172,168,186);
    readonly Color purple = Color.FromArgb(190,156,255);
    readonly Color orange = Color.FromArgb(255,157,94);
    readonly Color surface = Color.FromArgb(30,29,36);
    readonly Font small = new Font("Segoe UI",9,FontStyle.Bold);
    string notice;
    DateTime noticeUntil;
    bool trayTold, hotSendOk, hotOpenOk;

    Button ActionButton(string title,int x,int y,int width,int height,Color background,Color foreground) {
        var b = new Button {Text=title,FlatStyle=FlatStyle.Flat,BackColor=background,
            ForeColor=foreground,Bounds=new Rectangle(x,y,width,height),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        Controls.Add(b);
        return b;
    }
    public HistoryWindow(Action pair) {
        Text="TassClip";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(14,13,18);
        ForeColor=Color.WhiteSmoke;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(660,680);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        AllowDrop=true;
        Controls.Add(new PictureBox{Image=new Icon(Icon,48,48).ToBitmap(),Bounds=new Rectangle(22,19,48,48)});
        Controls.Add(new Label{Text="TassClip",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true,Left=76,Top=13});
        status.SetBounds(79,48,390,22);
        status.Click+=(s,e)=>{if(TassClip.Paused)TassClip.SetPaused(false);};
        Controls.Add(status);
        ActionButton("Parear celular",480,24,156,38,surface,purple).Click+=(s,e)=>pair();

        ActionButton("Enviar clipboard",24,88,300,48,purple,BackColor).Click+=(s,e)=>SendClipboard();
        ActionButton("Enviar arquivos",336,88,300,48,surface,orange).Click+=(s,e)=>ChooseFile();
        banner.SetBounds(24,146,500,24);banner.ForeColor=muted;banner.AutoEllipsis=true;
        Controls.Add(banner);
        cancel=ActionButton("Cancelar",536,142,100,28,surface,orange);
        cancel.Click+=(s,e)=>{TassClip.CancelShare();RefreshStatus();};
        read.SetBounds(27,174,609,26);read.Text="Celular pode ler o clipboard deste PC a qualquer momento (desliga ao sair)";
        read.ForeColor=muted;read.CheckedChanged+=(s,e)=>TassClip.SetRead(read.Checked);
        Controls.Add(read);

        Controls.Add(new Label{Text="Buscar",Left=24,Top=216,Width=62,ForeColor=muted});
        query.SetBounds(90,212,546,30);
        query.BackColor=surface;query.ForeColor=ForeColor;
        query.TextChanged+=(s,e)=>RefreshFeed();
        Controls.Add(query);
        empty.SetBounds(24,252,612,250);empty.BackColor=surface;empty.ForeColor=muted;empty.TextAlign=ContentAlignment.MiddleCenter;
        Controls.Add(empty);
        feed.SetBounds(24,252,612,250);
        feed.IntegralHeight=false;feed.ItemHeight=62;feed.BorderStyle=BorderStyle.None;
        feed.DrawMode=DrawMode.OwnerDrawFixed;feed.BackColor=surface;feed.ForeColor=ForeColor;
        feed.DrawItem+=PaintEntry;
        feed.SelectedIndexChanged+=(s,e)=>Preview();
        feed.DoubleClick+=(s,e)=>CopySelection();
        feed.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter)CopySelection();};
        Controls.Add(feed);
        detail.SetBounds(24,512,612,90);
        detail.Multiline=true;detail.ReadOnly=true;detail.ScrollBars=ScrollBars.Vertical;
        detail.BackColor=BackColor;detail.ForeColor=ForeColor;detail.BorderStyle=BorderStyle.None;
        Controls.Add(detail);
        thumb.SetBounds(546,512,90,90);
        thumb.BackColor=surface;thumb.SizeMode=PictureBoxSizeMode.Zoom;thumb.Visible=false;
        Controls.Add(thumb);
        ActionButton("Limpar histórico",24,620,156,38,surface,orange).Click+=(s,e)=>{
            TassClip.CancelShare();entries.Clear();query.Clear();RefreshFeed();RefreshStatus();
        };
        picture=ActionButton("Copiar imagem",312,620,156,38,surface,purple);
        picture.Click+=(s,e)=>{
            var item=feed.SelectedItem as Entry;
            if(item!=null&&item.file!=null)Say(item.file.CopyPicture()?"Imagem copiada. Cole com Ctrl+V.":"Não foi possível copiar esta imagem. Use Salvar como.");
        };
        copy=ActionButton("Copiar de novo",480,620,156,38,purple,BackColor);
        copy.Click+=(s,e)=>CopySelection();

        DragEnter+=(s,e)=>e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
        DragDrop+=(s,e)=>SendFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
        FormClosing+=(s,e)=>{
            if(e.CloseReason!=CloseReason.UserClosing)return;
            e.Cancel=true;Hide();
            if(!trayTold){trayTold=true;TassClip.Notify("Continuo ativo aqui na bandeja. Use Ctrl+Shift+V para enviar o clipboard ou Ctrl+Alt+C para abrir.");}
        };
        timer.Tick+=(s,e)=>RefreshStatus();
        VisibleChanged+=(s,e)=>{timer.Enabled=Visible;if(Visible)RefreshStatus();};
        RefreshFeed();RefreshStatus();
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        hotSendOk=RegisterHotKey(Handle,HotSend,ModCtrl|ModShift|ModNoRepeat,(uint)Keys.V);
        hotOpenOk=RegisterHotKey(Handle,HotOpen,ModCtrl|ModAlt|ModNoRepeat,(uint)Keys.C);
    }
    protected override void OnHandleDestroyed(EventArgs e){
        if(hotSendOk){UnregisterHotKey(Handle,HotSend);hotSendOk=false;}
        if(hotOpenOk){UnregisterHotKey(Handle,HotOpen);hotOpenOk=false;}
        base.OnHandleDestroyed(e);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==WmHotkey){
            int id=m.WParam.ToInt32();
            if(id==HotSend)SendClipboard(true);
            else if(id==HotOpen)OpenWindow();
            return;
        }
        base.WndProc(ref m);
    }
    public void OpenWindow(){
        Show(); WindowState=FormWindowState.Normal;Activate();
    }
    internal void ShowRead(bool on){read.Checked=on;}
    void Say(string text,bool balloon=false){
        notice=text;noticeUntil=DateTime.UtcNow.AddSeconds(6);RefreshStatus();
        if(balloon&&!Visible)TassClip.Notify(text);
    }
    internal void RefreshStatus(){
        var seen=TassClip.LastSeen;
        var ago=DateTime.UtcNow-seen;
        status.Cursor=TassClip.Paused?Cursors.Hand:Cursors.Default;
        if(TassClip.Paused){status.Text="●  Pausado. Clique para retomar";status.ForeColor=orange;}
        else if(ago.TotalSeconds<12){status.Text="●  Celular conectado";status.ForeColor=Color.LightGreen;}
        else {status.Text=seen.Ticks==0?"○  Aguardando o celular":"○  Celular visto às "+seen.ToLocalTime().ToString("HH:mm");status.ForeColor=muted;}

        TimeSpan left;int count;
        var waiting=TassClip.Waiting(out left,out count);
        cancel.Visible=waiting!=null;
        if(notice!=null&&DateTime.UtcNow>noticeUntil)notice=null;
        if(notice!=null)banner.Text=notice;
        else if(waiting!=null){
            string extra=count>1?" + "+(count-1):"";
            banner.Text="Abra o TassClip no celular para receber: "+waiting.Name+extra+"  ("+left.ToString(@"m\:ss")+")";
        }
        else banner.Text=Hint;
        banner.ForeColor=notice!=null||waiting!=null?orange:muted;
    }
    void Offer(IList<Parcel> items,bool balloon=false){
        if(TassClip.Paused){Say("O TassClip está pausado. Retome para enviar.",balloon);return;}
        TassClip.ShareAll(items);notice=null;RefreshStatus();
        if(balloon&&!Visible)TassClip.Notify(items.Count>1?items.Count+" arquivos prontos para o celular.":"Pronto para o celular: "+items[0].Name);
    }
    internal void SendClipboard(bool balloon=false){
        try{
            if(Clipboard.ContainsFileDropList()){
                var list=Clipboard.GetFileDropList();var files=new string[list.Count];list.CopyTo(files,0);
                SendFiles(files,balloon);return;
            }
            if(Clipboard.ContainsText()){
                var bytes=new UTF8Encoding(false).GetBytes(Clipboard.GetText());
                if(bytes.Length==0||bytes.Length>65536)Say("O texto precisa ter até 64 KB.",balloon);
                else Offer(new[]{new Parcel("Texto do clipboard",bytes,true)},balloon);
                return;
            }
            if(Clipboard.ContainsImage()){
                using(var image=Clipboard.GetImage())
                using(var stream=new MemoryStream()){
                    image.Save(stream,ImageFormat.Png);
                    if(stream.Length>Parcel.Max)Say("A imagem passa de 20 MB.",balloon);
                    else Offer(new[]{new Parcel("captura-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png",stream.ToArray())},balloon);
                }
                return;
            }
            Say("O clipboard está vazio. Copie algo primeiro.",balloon);
        }catch(System.Runtime.InteropServices.ExternalException){Say("Outro programa está usando o clipboard. Tente de novo.",balloon);}
    }
    void SendFiles(string[] files,bool balloon=false){
        if(files==null||files.Length==0)return;
        if(files.Length>20){Say("Envie até 20 arquivos por vez.",balloon);return;}
        var batch=new List<Parcel>(files.Length);
        for(int i=0;i<files.Length;i++){
            if(!File.Exists(files[i])){Say("Pastas não podem ser enviadas. Compacte em ZIP.",balloon);return;}
            try{
                using(var stream=File.OpenRead(files[i])){
                    if(stream.Length<1||stream.Length>Parcel.Max){Say(Path.GetFileName(files[i])+": precisa ter de 1 byte a 20 MB.",balloon);return;}
                    using(var reader=new BinaryReader(stream))
                        batch.Add(new Parcel(Path.GetFileName(files[i]),reader.ReadBytes((int)stream.Length)));
                }
            }catch(IOException error){Say(error.Message,balloon);return;}
            catch(UnauthorizedAccessException error){Say(error.Message,balloon);return;}
        }
        Offer(batch,balloon);
    }
    void ChooseFile(){
        using(var d=new OpenFileDialog{Title="Enviar ao celular",Multiselect=true})
            if(d.ShowDialog()==DialogResult.OK)SendFiles(d.FileNames);
    }
    protected override bool ProcessCmdKey(ref Message message,Keys keys){
        if(keys==(Keys.Control|Keys.V)&&!query.Focused){SendClipboard();return true;}
        return base.ProcessCmdKey(ref message,keys);
    }
    public void Record(bool incoming,string text,Parcel file=null){
        entries.Insert(0,new Entry{incoming=incoming,text=text,file=file});
        long bytes=0;
        for(int i=0;i<entries.Count;i++){
            if(entries[i].file!=null)bytes+=entries[i].file.Data.Length;
            if(i>=50||bytes>64*1024*1024){entries.RemoveRange(i,entries.Count-i);break;}
        }
        RefreshFeed();RefreshStatus();
        if(feed.Items.Count>0 && query.Text.Length==0)feed.SelectedIndex=0;
    }
    static string FormatBytes(int n){
        return n<1024?n+" B":n<1048576?Math.Round(n/1024.0)+" KB":(n/1048576.0).ToString("0.0")+" MB";
    }
    void SetThumb(Parcel file){
        var old=thumb.Image;thumb.Image=null;
        if(old!=null)old.Dispose();
        if(file==null||!file.IsPicture){thumb.Visible=false;detail.Width=612;return;}
        try{
            using(var ms=new MemoryStream(file.Data))
            using(var src=Image.FromStream(ms,false,false)){
                if((long)src.Width*src.Height<=50000000){
                    thumb.Image=new Bitmap(src);
                    thumb.Visible=true;detail.Width=510;return;
                }
            }
        }catch(Exception){}
        thumb.Visible=false;detail.Width=612;
    }
    void RefreshFeed(){
        var previous=feed.SelectedItem;
        feed.BeginUpdate();
        feed.Items.Clear();
        foreach(var item in entries)
            if(item.text.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0)feed.Items.Add(item);
        if(feed.Items.Count>0)feed.SelectedIndex=previous==null?0:Math.Max(0,feed.Items.IndexOf(previous));
        feed.EndUpdate();
        bool none=feed.Items.Count==0;
        empty.Visible=none;feed.Visible=detail.Visible=!none;
        if(none)SetThumb(null);
        empty.Text=entries.Count==0?"Nada por aqui ainda.\nNo celular, copie algo e toque em Colar e enviar ao PC.":"Nenhum resultado para esta busca.";
        Preview();
    }
    void Preview(){
        var item=feed.SelectedItem as Entry;
        copy.Visible=item!=null;copy.Text=item!=null && item.file!=null?"Salvar como…":"Copiar de novo";
        picture.Visible=item!=null&&item.file!=null&&item.file.IsPicture;
        SetThumb(item!=null?item.file:null);
        if(item==null){detail.Text="";return;}
        if(item.file!=null){
            detail.Text=item.file.Name+"\r\n"+FormatBytes(item.file.Data.Length)+(item.file.IsPicture?" • Imagem pronta para copiar ou salvar":" • Arquivo pronto para salvar");
        }else{
            detail.Text=item.text.Replace("\r\n","\n").Replace("\n","\r\n");
        }
    }
    void CopySelection(){
        var item=feed.SelectedItem as Entry;
        if(item==null)return;
        if(item.file!=null){try{item.file.Save();}catch(Exception error){MessageBox.Show(error.Message);}return;}
        try{Clipboard.SetText(item.text);copy.Text="Copiado!";}
        catch(System.Runtime.InteropServices.ExternalException){copy.Text="Tentar de novo";}
    }
    void PaintEntry(object sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        var item=(Entry)feed.Items[e.Index];
        var box=e.Bounds;
        using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(54,44,74):surface))
            e.Graphics.FillRectangle(brush,box);
        var line=new Rectangle(14,box.Top+7,box.Width-28,box.Height*2/5);
        string tag=item.incoming?"↓  Do celular":"↑  Para o celular";
        if(item.file!=null)tag+=(item.file.IsPicture?" • Imagem ":" • Arquivo ")+"("+FormatBytes(item.file.Data.Length)+")";
        TextRenderer.DrawText(e.Graphics,tag,small,line,item.incoming?purple:orange,TextFormatFlags.Left);
        TextRenderer.DrawText(e.Graphics,item.time.ToString("HH:mm"),small,line,muted,TextFormatFlags.Right);
        line.Offset(0,line.Height);
        TextRenderer.DrawText(e.Graphics,item.text.Replace('\n',' ').Replace('\r',' '),Font,line,ForeColor,
            TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
    internal void CheckHistory(){
        for(int i=0;i<55;i++)Record(i%2==0,"Teste "+i);
        if(entries.Count!=50||entries[49].text!="Teste 5")throw new Exception("Limit");
        query.Text="teste 54";
        if(feed.Items.Count!=1||detail.Text!="Teste 54")throw new Exception("Search");
        query.Clear();
    }
    protected override void Dispose(bool disposing){
        if(disposing){SetThumb(null);small.Dispose();timer.Dispose();}
        base.Dispose(disposing);
    }
}
