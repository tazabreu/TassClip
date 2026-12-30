using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

sealed class HistoryWindow : Form {
    sealed class Entry {
        internal string text;
        internal Parcel file;
        internal bool incoming;
        internal DateTime time = DateTime.Now;
    }
    readonly List<Entry> entries = new List<Entry>();
    readonly ListBox feed = new ListBox();
    readonly TextBox query = new TextBox(), detail = new TextBox();
    readonly Label status = new Label();
    readonly Button copy;
    readonly Color muted = Color.FromArgb(172,168,186);
    readonly Color purple = Color.FromArgb(190,156,255);
    readonly Color orange = Color.FromArgb(255,157,94);
    readonly Color surface = Color.FromArgb(30,29,36);
    readonly Font small = new Font("Segoe UI",9,FontStyle.Bold);

    Button ActionButton(string title,int x,int y,int width,Color background, Color foreground) {
        var b = new Button {Text=title,FlatStyle=FlatStyle.Flat,BackColor=background,
            ForeColor=foreground,Bounds=new Rectangle(x,y,width,36),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        Controls.Add(b);
        return b;
    }
    public HistoryWindow(Action showKey) {
        Text="TassClip";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(14,13,18);
        ForeColor=Color.WhiteSmoke;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(660,620);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(new PictureBox{Image=new Icon(Icon,48,48).ToBitmap(),Bounds=new Rectangle(22,19,48,48)});
        Controls.Add(new Label{Text="TassClip",Font=new Font("Segoe UI",20,FontStyle.Bold),AutoSize=true,Left=78,Top=20});
        ActionButton("Parear iPhone",480,24,156,surface,purple).Click+=(s,e)=>showKey();
        ActionButton("Enviar arquivo",312,24,155,surface,orange).Click+=(s,e)=>ChooseFile();
        Controls.Add(new Label{Text="TRANSFERÊNCIAS",Font=small,Left=24,Top=91,Width=154,ForeColor=purple});
        status.SetBounds(180,89,456,25);
        status.TextAlign=ContentAlignment.MiddleRight;
        status.ForeColor=muted;
        Controls.Add(status);
        Controls.Add(new Label{Text="Buscar",Left=24,Top=132,Width=62,ForeColor=muted});
        query.SetBounds(90,128,546,30);
        query.BackColor=surface;query.ForeColor=ForeColor;
        query.TextChanged+=(s,e)=>RefreshFeed();
        Controls.Add(query);
        feed.SetBounds(24,172,612,268);
        feed.IntegralHeight=false;feed.ItemHeight=66;feed.BorderStyle=BorderStyle.None;
        feed.DrawMode=DrawMode.OwnerDrawFixed;feed.BackColor=surface;
        feed.DrawItem+=PaintEntry;
        feed.SelectedIndexChanged+=(s,e)=>Preview();
        feed.DoubleClick+=(s,e)=>CopySelection();
        Controls.Add(feed);
        detail.SetBounds(24,450,612,90);
        detail.Multiline=true;detail.ReadOnly=true;detail.ScrollBars=ScrollBars.Vertical;
        detail.BackColor=BackColor;detail.ForeColor=ForeColor;detail.BorderStyle=BorderStyle.None;
        Controls.Add(detail);
        ActionButton("Limpar histórico",24,558,156,surface,orange).Click+=(s,e)=>{
            TassClip.Cancel();entries.Clear();query.Clear();RefreshFeed();
        };
        copy=ActionButton("Copiar de novo",480,558,156,purple,BackColor);
        copy.Click+=(s,e)=>CopySelection();
        FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        RefreshFeed();
    }
    public void OpenWindow(){
        Show(); WindowState=FormWindowState.Normal;Activate();
    }
    void ChooseFile(){
        using(var d=new OpenFileDialog()){
            if(d.ShowDialog()!=DialogResult.OK)return;
            try{
                using(var stream=d.OpenFile()){
                    if(stream.Length<1||stream.Length>Parcel.Max){MessageBox.Show("Escolha de 1 byte a 20 MiB.");return;}
                    using(var reader=new System.IO.BinaryReader(stream))
                        TassClip.Share(new Parcel(System.IO.Path.GetFileName(d.FileName),reader.ReadBytes((int)stream.Length)));
                }
                MessageBox.Show("Toque em Buscar arquivo do PC no iPhone em até 5 minutos. Apenas um download. Limpar histórico cancela o envio.");
            }catch(Exception ex){MessageBox.Show(ex.Message);}
        }
    }
    public void Record(bool incoming,string text,Parcel file=null){
        entries.Insert(0,new Entry{incoming=incoming,text=text,file=file});
        long bytes=0;
        for(int i=0;i<entries.Count;i++){
            if(entries[i].file!=null)bytes+=entries[i].file.Data.Length;
            if(i>=50||bytes>64*1024*1024){entries.RemoveRange(i,entries.Count-i);break;}
        }
        RefreshFeed();
        if(feed.Items.Count>0 && query.Text.Length==0)feed.SelectedIndex=0;
    }
    void RefreshFeed(){
        var previous=feed.SelectedItem;
        feed.BeginUpdate();
        feed.Items.Clear();
        foreach(var item in entries)
            if(item.text.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0)feed.Items.Add(item);
        if(feed.Items.Count>0)feed.SelectedIndex=previous==null?0:Math.Max(0,feed.Items.IndexOf(previous));
        feed.EndUpdate();
        status.Text=feed.Items.Count+" de "+entries.Count+"   ·   Últimos 50 desta sessão";
        Preview();
    }
    void Preview(){
        var item=feed.SelectedItem as Entry;
        copy.Enabled=item!=null;copy.Text=item!=null && item.file!=null?"Salvar como…":"Copiar de novo";
        detail.Text=item!=null?item.text:entries.Count==0?"Nenhuma transferência nesta sessão. Envie um texto pelo iPhone.":"Nenhum resultado para esta busca.";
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
        var line=new Rectangle(14,box.Top+5,box.Width-28,box.Height*2/5);
        TextRenderer.DrawText(e.Graphics,item.incoming?"↓  RECEBIDO":"↑  ENVIADO",small,line,item.incoming?purple:orange,TextFormatFlags.Left);
        TextRenderer.DrawText(e.Graphics,item.time.ToString("dd/MM   HH:mm:ss"),small,line,muted,TextFormatFlags.Right);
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
        using(var bmp=new Bitmap(Width,Height))DrawToBitmap(bmp,ClientRectangle);
    }
    protected override void Dispose(bool disposing){
        if(disposing)small.Dispose();
        base.Dispose(disposing);
    }
}



