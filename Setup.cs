using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Win32;
using System.Net;
using System.Threading;
using System.Text.RegularExpressions;

[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly:System.Reflection.AssemblyProduct("TassClip")]
static class Setup {
    const string Url="https://github.com/tazabreu/TassClip/releases/latest";
    static string DirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TassClip");
    static string Auto=Path.Combine(DirectoryPath,"check-updates");
    public static int Install(){
        if(MessageBox.Show("Instalar o TassClip 1.0 para este usuário, criar um atalho no menu Iniciar e iniciar na bandeja com o Windows? Feche a versão anterior antes de continuar.","TassClip",MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
        try{
            Directory.CreateDirectory(DirectoryPath);
            string dest=Path.Combine(DirectoryPath,"TassClip.exe");
            if(!String.Equals(dest,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))File.Copy(Application.ExecutablePath,dest,true);
            using(var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                run.SetValue("TassClip","\""+dest+"\" --tray");
            var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=((dynamic)shell).CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"TassClip.lnk"));
            link.TargetPath=dest;link.Save();
            if(MessageBox.Show("Consultar novas versões no GitHub ao iniciar? A instalação de atualizações exige confirmação.","TassClip",MessageBoxButtons.YesNo)==DialogResult.Yes)File.WriteAllText(Auto,"1");
            else File.Delete(Auto);
            Process.Start(dest,"--setup");
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Instalação incompleta");return 1;}
    }
    public static void Check(Control form){
        if(!File.Exists(Auto))return;
        ThreadPool.QueueUserWorkItem(delegate{
            try{
                var request=(HttpWebRequest)WebRequest.Create(Url);
                request.AllowAutoRedirect=false;request.Timeout=6000;request.UserAgent="TassClip/1.0";
                using(var response=request.GetResponse()){
                    var match=Regex.Match(response.Headers["Location"]??"","/tag/v([0-9.]+)$");
                    if(match.Success && new Version(match.Groups[1].Value)>typeof(Setup).Assembly.GetName().Version)
                        form.BeginInvoke(new Action(()=>Open()));
                }
            }catch(WebException){}catch(InvalidOperationException){}catch(ArgumentException){}catch(FormatException){}catch(OverflowException){}
        });
    }
    public static void Open(){
        if(MessageBox.Show("Abrir a página da versão mais recente no GitHub?","TassClip",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(Url);
    }
}
