using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Text.RegularExpressions;

sealed class PairWindow : Form {
    const int MaxCodes=5;
    readonly Func<Link> probe;
    readonly Label[] steps=new Label[3];
    readonly Label help=new Label();
    readonly PictureBox image=new PictureBox();
    readonly Button action;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=1000};
    readonly Color purple=Color.FromArgb(190,156,255),muted=Color.FromArgb(172,168,186),surface=Color.FromArgb(30,29,36);
    readonly int before=TassClip.Pairings;
    Link link;
    Process enabling;
    bool checking;
    int ticks,codes,closing;

    public PairWindow(Func<Link> probe){
        this.probe=probe;
        Text="TassClip • Parear celular";
        ClientSize=new Size(480,610);
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(14,13,18);ForeColor=Color.White;Font=new Font("Segoe UI",10);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        for(int i=0;i<3;i++){
            steps[i]=new Label{Left=24,Top=18+i*27,Width=432,Height=25,ForeColor=muted};
            Controls.Add(steps[i]);
        }
        image.SetBounds(93,108,294,294);
        Controls.Add(image);
        help.SetBounds(24,412,432,84);
        help.TextAlign=ContentAlignment.TopCenter;
        Controls.Add(help);
        action=Make("",504,purple,BackColor);
        action.Click+=(s,e)=>Act();
        Make("Ver chave para Atalhos do iPhone",556,surface,muted).Click+=(s,e)=>TassClip.ShowKey();
        timer.Tick+=(s,e)=>Tick();
        Shown+=(s,e)=>{Probe();timer.Start();};
        FormClosed+=(s,e)=>{timer.Stop();TassClip.CancelPairing();StopEnabling();};
        Apply(null);
    }
    Button Make(string text,int top,Color back,Color front){
        var b=new Button{Text=text,Left=24,Top=top,Width=432,Height=40,FlatStyle=FlatStyle.Flat,BackColor=back,ForeColor=front,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        Controls.Add(b);
        return b;
    }
    void StopEnabling(){
        if(enabling==null)return;
        try{if(!enabling.HasExited)enabling.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        enabling.Dispose();enabling=null;
    }
    void Tick(){
        ticks++;
        if(closing>0){if(--closing==0)Close();return;}
        if(TassClip.Pairings!=before){
            closing=3;SetImage(null);
            steps[2].Text="✓  Celular pareado";steps[2].ForeColor=Color.LightGreen;
            help.Text="Tudo pronto. No celular, toque em Colar e enviar.";
            action.Visible=false;
            return;
        }
        if(ticks%3==0&&(link==null||link.State!=LinkState.Ready))Probe();
        else if(link!=null&&link.State==LinkState.Ready&&!TassClip.Paused&&codes>0&&!TassClip.TicketAlive)NextCode();
    }
    void Probe(){
        if(checking)return;
        checking=true;
        ThreadPool.QueueUserWorkItem(delegate{
            Link found=null;
            try{found=probe();}catch(Exception){}
            try{BeginInvoke(new Action(()=>{checking=false;Apply(found);}));}catch(InvalidOperationException){}
        });
    }
    void Mark(int index,bool done,string text){
        steps[index].Text=(done?"✓  ":(index+1)+".  ")+text;
        steps[index].ForeColor=done?Color.LightGreen:muted;
    }
    void SetImage(Image next){
        var old=image.Image;image.Image=next;
        if(old!=null)old.Dispose();
    }
    void Offer(string button,string text){action.Visible=button!=null;action.Text=button??"";help.Text=text;}

    internal void Apply(Link next){
        if(closing>0)return;
        link=next;
        var state=next==null?(LinkState?)null:next.State;
        Mark(0,state!=null&&state!=LinkState.Missing&&state!=LinkState.LoggedOut,"Tailscale conectado neste PC");
        Mark(1,state==LinkState.Ready,"Conexão privada ativa");
        Mark(2,false,"Escanear o QR com a câmera do celular");
        if(state!=LinkState.Ready)SetImage(null);
        if(state==null)Offer(null,"Verificando o Tailscale…");
        else if(state==LinkState.Missing)Offer("Baixar o Tailscale","O Tailscale liga o PC e o celular por uma rede só sua. Instale nos dois. Esta janela avança sozinha.");
        else if(state==LinkState.LoggedOut)Offer("Abrir o Tailscale","Entre na sua conta no PC. Use a mesma conta no celular. Esta janela avança sozinha.");
        else if(state==LinkState.Off){
            bool running=false;
            try{running=enabling!=null&&!enabling.HasExited;}catch(InvalidOperationException){}
            Offer(running?null:"Ativar conexão privada",running?"Ativando… Se o navegador abrir, autorize HTTPS no Tailscale e volte aqui.":"Um clique libera o TassClip somente para os seus aparelhos no Tailscale.");
        }
        else if(state==LinkState.Busy)Offer(null,"A porta 8443 do Tailscale já está em uso por outro programa. Libere com: tailscale serve --https=8443 off");
        else if(state==LinkState.Public)Offer(null,"A porta 8443 está pública (Funnel ligado). Desligue antes de parear: tailscale funnel --https=8443 off");
        else if(TassClip.Paused)Offer("Retomar o TassClip","O TassClip está pausado.");
        else {codes=0;NextCode();}
    }
    void NextCode(){
        if(!Regex.IsMatch(link.Address,@"\Ahttps://[a-z0-9-]+\.[a-z0-9.-]+\.ts\.net:8443\z",RegexOptions.IgnoreCase)||link.Address.Length>100){
            SetImage(null);Offer(null,"Endereço inesperado do Tailscale: "+link.Address);return;
        }
        if(codes>=MaxCodes){codes=0;SetImage(null);Offer("Gerar novo QR","O QR expirou.");return;}
        codes++;
        SetImage(PairCode.Render(link.Address+"/#"+TassClip.Issue()));
        Offer(null,"Aponte a câmera do celular e abra o link. O Tailscale precisa estar ligado no celular.\nO QR se renova sozinho. Não compartilhe.");
    }
    void Act(){
        try{
            if(link==null)return;
            if(link.State==LinkState.Missing)Tailscale.Download();
            else if(link.State==LinkState.LoggedOut)Tailscale.OpenApp();
            else if(link.State==LinkState.Off){StopEnabling();enabling=Tailscale.Enable();Apply(link);}
            else if(link.State==LinkState.Ready){if(TassClip.Paused)TassClip.SetPaused(false);Apply(link);}
        }catch(Exception error){help.Text=error.Message;}
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();SetImage(null);StopEnabling();}
        base.Dispose(disposing);
    }
}
