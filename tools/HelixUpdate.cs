// .NET Framework helper copied outside the app folder before starting a swap.
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
class HelixUpdate {
    static Process Start(string folder,string signal) {
        var info=new ProcessStartInfo(Path.Combine(folder,"Helix.exe")){UseShellExecute=false,WorkingDirectory=folder};
        if(signal!=null)info.EnvironmentVariables["HELIX_FIRST_PAINT"]=signal;
        return Process.Start(info);
    }
    static int Main(string[] args){
        if(args.Length!=4)return 2;
        string app=args[1],stage=args[2],token=args[3];
        Guid guid;
        if(!Guid.TryParseExact(token,"N",out guid)||stage!=app+".next-"+token||
           !File.Exists(Path.Combine(stage,"Helix.exe"))||!File.Exists(Path.Combine(app,"Helix.exe")))return 2;
        string backup=app+".backup-"+token;
        string result=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Helix","update-status.txt");
        bool moved=false,swapped=false;
        Process child=null;
        try{
            Process parent=null;
            try{parent=Process.GetProcessById(int.Parse(args[0]));}catch(ArgumentException){}
            if(parent!=null)using(var old=parent){
                if(!old.WaitForExit(45000))return 3;
            }
            Thread.Sleep(600);
            Directory.Move(app,backup);moved=true;
            Directory.Move(stage,app);swapped=true;
            string signal="Helix-Ready-"+token;
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){
                child=Start(app,signal);
                for(int i=0;i<180&&!child.HasExited;i++){
                    if(ready.WaitOne(250)&&!child.WaitForExit(2000)){
                        try{File.WriteAllText(result,"OK "+backup);}catch{}
                        return 0;
                    }
                }
                throw new IOException();
            }
        }catch{
            try{
                if(child!=null&&!child.HasExited){child.Kill();child.WaitForExit(8000);}
                if(swapped)Directory.Move(app,stage);
                if(moved)Directory.Move(backup,app);
                try{File.WriteAllText(result,"Rollback "+app);}catch{}
                Start(app,null);
            }catch{MessageBox.Show("Helix update interrupted. Backup location: "+backup);}
            return 1;
        }
    }
}
