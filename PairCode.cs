using System;
using System.Text;
using System.Collections.Generic;
using System.Drawing;

// ISO QR Model 2, version 6-L, byte mode, fixed mask 0.
static class PairCode {
    const int N=41;
    static int Multiply(int a,int b){
        int z=0;
        for(;b>0;b>>=1){
            if((b&1)!=0)z^=a;
            a=(a<<1)^((a&128)!=0?285:0);
        }
        return z;
    }
    static int[] Parity(int[] data){
        var gen=new int[18]; gen[17]=1;
        int root=1;
        for(int i=0;i<18;i++){
            for(int j=0;j<18;j++)
                gen[j]=Multiply(gen[j],root)^(j==17?0:gen[j+1]);
            root=Multiply(root,2);
        }
        var result=new int[18];
        foreach(int b in data){
            int factor=b^result[0];
            for(int j=0;j<18;j++)
                result[j]=(j==17?0:result[j+1])^Multiply(gen[j],factor);
        }
        return result;
    }
    static List<int> Encode(string url){
        var bytes=Encoding.UTF8.GetBytes(url);
        if(bytes.Length>134)throw new ArgumentException("Endereço muito longo para o QR.");
        var data=new List<int>{64|(bytes.Length>>4)};
        int last=bytes.Length&15;
        foreach(byte b in bytes){data.Add(last*16+(b>>4));last=b&15;}
        data.Add(last*16);
        for(int i=0;data.Count<136;i++)data.Add(i%2==0?236:17);
        int[] a=data.GetRange(0,68).ToArray(), b2=data.GetRange(68,68).ToArray();
        var code=new List<int>();
        for(int i=0;i<68;i++){code.Add(a[i]);code.Add(b2[i]);}
        a=Parity(a);b2=Parity(b2);
        for(int i=0;i<18;i++){code.Add(a[i]);code.Add(b2[i]);}
        return code;
    }
    public static Bitmap Render(string url){
        var code=Encode(url);
        var grid=new bool?[N,N];
        for(int i=0;i<N;i++)grid[i,6]=grid[6,i]=i%2==0;
        foreach(Point p in new[]{new Point(3,3),new Point(37,3),new Point(3,37),new Point(34,34)}){
            int r=p.X==34?2:4;
            for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++){
                int d=Math.Max(Math.Abs(x),Math.Abs(y));
                if(p.X+x>=0&&p.X+x<N&&p.Y+y>=0&&p.Y+y<N)
                    grid[p.X+x,p.Y+y]=r==2?d!=1:d!=2&&d!=4;
            }
        }
        for(int i=0;i<15;i++){
            bool bit=(0x77c4&(1<<i))!=0;
            if(i<8)grid[8,i<6?i:i+1]=grid[N-1-i,8]=bit;
            else grid[i==8?7:14-i,8]=grid[8,N-15+i]=bit;
        }
        grid[8,N-8]=true;
        int k=0;
        bool up=true;
        for(int right=N-1;right>0;right-=2){
            if(right==6)right--;
            for(int j=0;j<N;j++)for(int dx=0;dx<2;dx++){
                int x=right-dx,y=up?N-1-j:j;
                if(grid[x,y].HasValue)continue;
                bool bit=k<code.Count*8&&(code[k/8]&(128>>(k%8)))!=0;
                grid[x,y]=bit^((x+y)%2==0);k++;
            }
            up=!up;
        }
        if(k!=1383)throw new InvalidOperationException();
        var image=new Bitmap(294,294);
        using(var g=Graphics.FromImage(image)){
            g.Clear(Color.White);
            for(int y=0;y<N;y++)for(int x=0;x<N;x++)
                if(grid[x,y]==true)g.FillRectangle(Brushes.Black,(x+4)*6,(y+4)*6,6,6);
        }
        return image;
    }
}
