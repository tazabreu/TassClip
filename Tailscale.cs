using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

enum LinkState { Missing, LoggedOut, Off, Busy, Public, Ready }

sealed class Link {
    internal LinkState State;
    internal string Address;
}

// Reads the local Tailscale state so the user never has to copy an address by hand.
static class Tailscale {
    const string Target="http://127.0.0.1:49361";
    const string Port="8443";

    static string Find(string file){
        var folders=new List<string>{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Tailscale")};
        folders.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        foreach(var folder in folders){
            try{
                if(folder.Length==0||!Path.IsPathRooted(folder))continue;
                var full=Path.Combine(folder,file);
                if(File.Exists(full))return full;
            }catch(ArgumentException){}
        }
        return null;
    }
    static ProcessStartInfo Info(string arguments){
        return new ProcessStartInfo(Find("tailscale.exe"),arguments){UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
    }
    static Dictionary<string,object> Query(string arguments){
        using(var p=Process.Start(Info(arguments))){
            var text=p.StandardOutput.ReadToEndAsync();
            p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(6000)){try{p.Kill();}catch(InvalidOperationException){}return null;}
            try{return new JavaScriptSerializer{MaxJsonLength=20000000}.DeserializeObject(text.Result) as Dictionary<string,object>;}
            catch(ArgumentException){return null;}
        }
    }
    static object Get(object map,string name){
        var d=map as Dictionary<string,object>;object value;
        return d!=null&&d.TryGetValue(name,out value)?value:null;
    }
    internal static Link Check(){
        if(Find("tailscale.exe")==null)return new Link{State=LinkState.Missing};
        var status=Query("status --json");
        var host=((Get(Get(status,"Self"),"DNSName") as string)??"").TrimEnd('.');
        if((Get(status,"BackendState") as string)!="Running"||host.Length==0)return new Link{State=LinkState.LoggedOut};
        return Read(host,Query("serve status --json"));
    }
    internal static Link Read(string host,Dictionary<string,object> serve){
        var site=host+":"+Port;
        var link=new Link{Address="https://"+site,State=LinkState.Off};
        if(Equals(Get(Get(serve,"AllowFunnel"),site),true)){link.State=LinkState.Public;return link;}
        var web=Get(Get(serve,"Web"),site);
        if(web!=null){
            var proxy=Get(Get(Get(web,"Handlers"),"/"),"Proxy") as string;
            link.State=proxy==Target?LinkState.Ready:LinkState.Busy;
        }else if(Get(Get(serve,"TCP"),Port)!=null)link.State=LinkState.Busy;
        return link;
    }
    // Turns on private Serve. Opens Tailscale's own consent page when the network still needs it.
    internal static Process Enable(){
        var p=new Process{StartInfo=Info("serve --bg --https="+Port+" "+Target)};
        bool opened=false;
        DataReceivedEventHandler read=(s,e)=>{
            var match=Regex.Match(e.Data??"",@"https://login\.tailscale\.com/[A-Za-z0-9/?=&%._-]+");
            if(match.Success&&!opened){opened=true;Process.Start(match.Value);}
        };
        p.OutputDataReceived+=read;p.ErrorDataReceived+=read;
        p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
        return p;
    }
    internal static void OpenApp(){
        var app=Find("tailscale-ipn.exe");
        if(app!=null)Process.Start(app);
    }
    internal static void Download(){Process.Start("https://tailscale.com/download/windows");}
}
