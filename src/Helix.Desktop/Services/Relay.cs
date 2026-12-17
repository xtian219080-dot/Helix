using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using Helix.Core.Models;

namespace Helix.Desktop.Services;
public sealed partial class HelixAppController
{
    private string agentCandidate="",runningId="";
    private CancellationTokenSource? relayCancel;
    private void DetectAgent(){
        var dirs=(Environment.GetEnvironmentVariable("PATH")??"").Split(';').Concat(new[]{
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Antigravity")});
        foreach(var file in new[]{"agy.exe","Antigravity.exe"})
            foreach(var dir in dirs)try{
                var path=Path.Combine(dir.Trim('"'),file);
                if(Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&File.Exists(path)){agentCandidate=path;return;}
            }catch{}
    }
    private static string Fingerprint(string path){
        using var input=File.OpenRead(path);using var hash=SHA256.Create();
        return Convert.ToBase64String(hash.ComputeHash(input));
    }
    private static bool AskRelay(string details)=>System.Windows.MessageBox.Show(details,"Helix   /   Synapse",
        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    private void RememberAgent(){
        if(State.AgentExe==""||State.AgentHash=="")return;
        var old=State.SavedAgents.FirstOrDefault(a=>a.Path.Equals(State.AgentExe,StringComparison.OrdinalIgnoreCase)&&a.Mode==State.AgentMode);
        if(old==null){old=new AgentChoice();State.SavedAgents.Add(old);}
        old.Hash=State.AgentHash;old.Mode=State.AgentMode;old.Path=State.AgentExe;
    }
    private void SetupRelay(JsonElement root){
        string op=root.GetProperty("op").GetString()??"";
        if(relayCancel!=null){Announce("请等待当前任务结束");return;}
        if(op=="clearBrowser"){State.BrowserExe="";}
        else if(op=="activate" || op=="removeAgent"){
            var id=root.GetProperty("id").GetString();
            var chosen=State.SavedAgents.FirstOrDefault(a=>a.Id==id);
            if(chosen==null)return;
            if(op=="removeAgent"){
                if(chosen.Path==State.AgentExe && chosen.Mode==State.AgentMode)State.AgentExe=State.AgentHash=State.AgentMode="";
                State.SavedAgents.Remove(chosen);
            }else{
                try{
                    if(Fingerprint(chosen.Path)!=chosen.Hash)throw new IOException();
                    State.AgentExe=chosen.Path;State.AgentHash=chosen.Hash;State.AgentMode=chosen.Mode;
                }catch{SettingsWindow?.PostToWeb(new{type="toast",text="文件已变化或不在原位置，请重新选择"});return;}
            }
        }
        else if(op=="undo"){
            if(State.Policies.Count>1)State.Policies.RemoveAt(State.Policies.Count-1);
        }else if(op=="均衡"||op=="节省"||op=="专注"){
            if(State.Policies.Last()!=op)State.Policies.Add(op);
        }else if(op=="forget"){State.AgentExe=State.AgentHash=State.AgentMode="";}
        else if(op=="browser"||op=="cli"||op=="desktop"||op=="detected"){
            try{
                var picker=new Microsoft.Win32.OpenFileDialog{Filter=op=="cli"?"Antigravity CLI|agy.exe":"Windows 应用|*.exe",CheckFileExists=true};
                if(op!="detected" && picker.ShowDialog()!=true)return;
                string path=op=="detected"?agentCandidate:picker.FileName;
                if(!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.StartsWith(@"\\")||!File.Exists(path))return;
                string name=Path.GetFileName(path).ToLowerInvariant();
                if(op=="browser"){
                    if(!new[]{"chrome.exe","msedge.exe","firefox.exe","brave.exe"}.Contains(name)){Announce("仅支持 Chrome、Edge、Firefox 和 Brave");return;}
                    State.BrowserExe=path;
                }else{
                    bool cli=name=="agy.exe"&&op!="desktop";
                    if(!AskRelay(path+"\n\n"+(cli?"允许按次确认后后台调用此 CLI？":"允许按次确认后向该应用的空白对话框填写草稿？")))return;
                    var hash=Fingerprint(path);
                    State.AgentExe=path;State.AgentHash=hash;State.AgentMode=cli?"cli":"desktop";RememberAgent();
                }
            }catch{Announce("无法验证该程序");return;}
        }else if(op=="web"){
            string url=root.GetProperty("site").GetString() switch{
                "Codex"=>"https://chatgpt.com/codex","ChatGPT"=>"https://chatgpt.com/","Gemini"=>"https://gemini.google.com/",_=>""};
            if(url==""||State.BrowserExe=="")return;
            try{
                if(!AskRelay("在前台打开 "+url+"？不会自动提交任务。"))return;
                Process.Start(new ProcessStartInfo(State.BrowserExe,url){UseShellExecute=false});
                Announce("已请求打开网页，尚未提交任务");
            }catch{Announce("打开失败，请检查浏览器设置");}
            return;
        }else return;
        try{_store.Save(State);}catch{SettingsWindow?.PostToWeb(new{type="toast",text="偏好未写入磁盘，请重试"});return;}
        BroadcastState();GateWindow?.PostToWeb(new{type="relayConfigured"});
        SettingsWindow?.PostToWeb(new{type="toast",text="偏好已保存"});
    }

    // Only write a single empty, named prompt in an already-running, verified process.
    private static string FillAgent(string exe,string packet){
        var matches=new List<ValuePattern>();
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
            using(p){
                if(p.MainWindowHandle==IntPtr.Zero||!string.Equals(p.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase))continue;
                var win=AutomationElement.FromHandle(p.MainWindowHandle);
                var edits=win.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                foreach(AutomationElement field in edits){
                    var c=field.Current;
                    if(c.IsPassword||!c.IsEnabled||c.IsOffscreen||c.ProcessId!=p.Id||
                        !new[]{"prompt","chat input","message","ask anything","输入消息","对话输入框"}.Contains(c.Name.Trim().ToLowerInvariant()))continue;
                    if(field.TryGetCurrentPattern(ValuePattern.Pattern,out var v)&&v is ValuePattern value&&!value.Current.IsReadOnly&&value.Current.Value=="")
                        matches.Add(value);
                }
            }
        }
        if(matches.Count!=1||matches[0].Current.Value!="")return "没有唯一可写的空白对话框，请打开 Agent 新对话或手动复制";
        matches[0].SetValue(packet);
        return matches[0].Current.Value==packet?"已填入草稿，请自行检查并提交":"请核对输入框，未自动提交";
    }

    private static async Task<string> Drain(StreamReader reader){
        var data=new StringBuilder();char[] buf=new char[1024];int count;
        while((count=await reader.ReadAsync(buf,0,buf.Length).ConfigureAwait(false))>0)
            if(data.Length<3800)data.Append(buf,0,Math.Min(count,3800-data.Length));
        return data.ToString().Trim();
    }
    private static async Task<string> RunAgy(string path,string packet,CancellationToken token){
        var dir=Path.Combine(Path.GetTempPath(),"Helix-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var arg=System.Text.RegularExpressions.Regex.Replace(packet,@"(\\*)""",m=>m.Groups[1].Value+m.Groups[1].Value+"\\\"");
            using var p=new Process{StartInfo=new ProcessStartInfo(path,"--mode plan -p \""+arg+"\""){
                WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8}};
            token.ThrowIfCancellationRequested();
            if(!p.Start())throw new IOException();
            p.StandardInput.Close();
            using var stop=token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}});
            var output=Drain(p.StandardOutput);var error=Drain(p.StandardError);
            while(!p.HasExited)await Task.Delay(150,token).ConfigureAwait(false);
            var drained=Task.WhenAll(output,error);
            if(await Task.WhenAny(drained,Task.Delay(4000,token)).ConfigureAwait(false)!=drained)throw new IOException();
            token.ThrowIfCancellationRequested();
            if(p.ExitCode!=0)throw new IOException();
            var answer=await output.ConfigureAwait(false);
            return answer.Length>=3800?answer+"\n[长回复已截断，请核对]":answer;
        }finally{try{Directory.Delete(dir,false);}catch{}}
    }
    private async Task RunRelay(SynapseTask t,string op){
        void Send(string error=""){BroadcastState();GateWindow?.PostToWeb(new{type="synapseReply",id=t.Id,op,error});}
        if(relayCancel!=null||t.Status!="待接力"||t.Log.Count>=98){Send("任务忙或尚未准备好");return;}
        string exe=State.AgentExe,hash=State.AgentHash;
        bool model=op=="model",fill=op=="fill";
        if(model&&string.IsNullOrEmpty(_apiKey)){Send("请配置模型密钥");return;}
        if(!model && (State.AgentMode!=(fill?"desktop":"cli")||!File.Exists(exe))){Send("请先选择对应的本地 Agent");return;}
        string label=model?State.Config.Model+" · "+State.Config.Endpoint:exe;
        string packet=t.Packet;
        using var cancel=new CancellationTokenSource();
        relayCancel=cancel;runningId=t.Id;
        try{
            if(!AskRelay(label+"\n\n"+(model?"发送预览中的任务包给当前模型生成文本？可能产生 API 费用。":fill?"只填写预览中的任务包，不提交。请确认目标应用已打开空白对话。":"后台运行 agy 规划模式？使用现有登录及权限，任务文本会出现在本机进程参数中，请勿包含隐私。")+"\n\n"+string.Concat(t.Need.Take(160))))return;
            if(!State.SynapseTasks.Contains(t)||t.Packet!=packet||t.Status!="待接力")return;
            if(!model && await Task.Run(()=>Fingerprint(exe))!=hash){Send("程序已变化，请重新选择并授权");return;}
            if(!State.SynapseTasks.Contains(t)||t.Status!="待接力")return;
            if(fill){
                var note=await Task.Run(()=>FillAgent(exe,packet));
                t.Change("draft",note,"");SaveState();Send(note);return;
            }
            if(!t.Change("begin","请求执行 · "+(model?State.Config.Model:"Antigravity CLI"),""))return;
            _store.Save(State);Send();
            cancel.CancelAfter(TimeSpan.FromMinutes(5));
            string answer;
            if(model){
                var result=await _chatClient.StreamChatAsync(State.Config.Endpoint,_apiKey,State.Config.Model,
                    "按确认的方案生成文字成果。不可调用工具，不得声称执行了外部操作。",[],packet,null,_=>{},cancel.Token,
                    enableTools:false,maxOutput:State.Policies.Last()=="节省"?500:1200);
                if(!result.Success)throw new IOException();
                answer=result.FullText.Trim();
            }else answer=await RunAgy(exe,packet,cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            if(answer.Length==0)throw new IOException();
            t.Change("received",answer.Length>3900?answer.Substring(0,3900)+"\n[长回复已截断]":answer,"");
        }catch{
            if(t.Status=="执行中")t.Change("interrupted",cancel.IsCancellationRequested?"停止或超时，外部操作可能仍在进行":"未取得有效回复，请检查登录、权限与版本，避免重复执行","");
            else {Send("无法完成接力，请核对目标应用");return;}
        }finally{relayCancel=null;runningId="";}
        try{_store.Save(State);Send();}catch{Send("保存失败，请保留当前成果");}
    }
}
