using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Helix.Desktop.Services;
public sealed partial class HelixAppController
{
    private bool checkingUpdate;
    private const string ReleaseRepo="xtian219080-dot/Helix";
    private static void ReportReady(){
        var signal=Environment.GetEnvironmentVariable("HELIX_FIRST_PAINT");
        if(signal==null||!Regex.IsMatch(signal,@"^Helix-Ready-[a-f0-9]{32}$"))return;
        Environment.SetEnvironmentVariable("HELIX_FIRST_PAINT",null);
        try{using var ready=EventWaitHandle.OpenExisting(signal);ready.Set();}catch{}
    }
    private static void ExtractRelease(byte[] content,string digest,string stage){
        using var sha=SHA256.Create();
        if(!string.Equals("sha256:"+BitConverter.ToString(sha.ComputeHash(content)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
        using var zip=new ZipArchive(new MemoryStream(content),ZipArchiveMode.Read);
        if(zip.Entries.Count>1500 || zip.Entries.Sum(e=>e.Length)>256L*1024*1024)throw new InvalidDataException();
        foreach(var entry in zip.Entries){
            var name=entry.FullName.Replace('\\','/');
            if(name.EndsWith("/")&&entry.Length==0)continue;
            if(!Regex.IsMatch(name,@"^[a-zA-Z0-9_./ -]+$")||name.Split('/').Any(s=>s.Length==0||s.EndsWith(".")||s.EndsWith(" ")))
                throw new InvalidDataException();
            string target=Path.GetFullPath(Path.Combine(stage,name));
            if(!target.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var source=entry.Open();using var dest=File.Open(target,FileMode.CreateNew,FileAccess.Write);
            source.CopyTo(dest);
        }
        foreach(string path in new[]{"Helix.exe","Helix.Core.dll","UI/gate.js","UI/gate.html","Helix.Update.exe"})
            if(!File.Exists(Path.Combine(stage,path)))throw new InvalidDataException();
    }
    private async Task CheckUpdate(){
        if(checkingUpdate)return;
        checkingUpdate=true;
        void Note(string text)=>GateWindow?.PostToWeb(new{type="updateNote",text});
        try{
            Note("正在查询 GitHub 正式发布…");
            using var client=new HttpClient{Timeout=TimeSpan.FromMinutes(2),MaxResponseContentBufferSize=64L*1024*1024};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Helix-Desktop/0.30");
            using var response=await client.GetAsync("https://api.github.com/repos/"+ReleaseRepo+"/releases/latest");
            if(response.StatusCode==System.Net.HttpStatusCode.NotFound){Note("未找到公开正式版，当前版本保持不变");return;}
            response.EnsureSuccessStatusCode();
            using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            string tag=doc.RootElement.GetProperty("tag_name").GetString()??"";
            if(!Regex.IsMatch(tag,@"^v[0-9]+\.[0-9]+(\.[0-9]+)?$")){Note("正式版标签格式不匹配");return;}
            var version=Version.Parse(tag.Substring(1));
            if(version<=Version.Parse(State.Version.Split('-')[0])){Note("没有更高的正式版本");return;}
            var name="Helix-"+tag+"-win-x64.zip";
            var asset=doc.RootElement.GetProperty("assets").EnumerateArray().Single(a=>a.GetProperty("name").GetString()==name);
            string digest=asset.GetProperty("digest").GetString()??"";
            if(!Regex.IsMatch(digest,"^sha256:[a-f0-9]{64}$"))throw new InvalidDataException();
            var app=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if(!File.Exists(Path.Combine(app,"Helix.Update.exe"))||!File.Exists(Path.Combine(app,"Helix.exe"))||
                (File.GetAttributes(app)&FileAttributes.ReparsePoint)!=0||
                _dataDir.StartsWith(app+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            if(Directory.GetParent(app)==null || Directory.GetDirectories(app).Any(d=>
                !new[]{"assets","ui","runtimes","helix.exe.webview2"}.Contains(Path.GetFileName(d).ToLowerInvariant()))||
                Directory.GetFiles(app).Any(f=>!new[]{".exe",".dll",".md",".config",".json"}.Contains(Path.GetExtension(f).ToLowerInvariant()))){
                Note("请将程序置于独立目录，未修改当前文件");return;
            }
            var token=Guid.NewGuid().ToString("N");var stage=app+".next-"+token;
            Note("下载并校验 "+tag+"…");
            var data=await client.GetByteArrayAsync("https://github.com/"+ReleaseRepo+"/releases/download/"+tag+"/"+name);
            await Task.Run(()=>ExtractRelease(data,digest,stage));
            var binary=FileVersionInfo.GetVersionInfo(Path.Combine(stage,"Helix.exe"));
            if(binary.FileMajorPart!=version.Major||binary.FileMinorPart!=version.Minor||binary.FileBuildPart!=Math.Max(0,version.Build))throw new InvalidDataException();
            if(!AskRelay("安装 "+ReleaseRepo+" 的 "+tag+" 并重启？\n已核对 GitHub 发布包摘要，未验证独立签名。请保存未提交的草稿。\n旧程序目录整体保留为备份，个人数据另存。")){
                Note("已暂缓，未替换程序");return;
            }
            if(queued||relayCancel!=null||_isStreaming||synapseAnalysis!=null){Note("仍有活动任务，稍后再试");return;}
            _store.Save(State);
            File.Copy(Path.Combine(_dataDir,"state.dat"),Path.Combine(_dataDir,"state-"+token+".bak"));
            string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Helix-update-"+token)).FullName;
            string helper=Path.Combine(temp,"Helix.Update.exe");
            File.Copy(Path.Combine(app,"Helix.Update.exe"),helper);
            var proc=Process.Start(new ProcessStartInfo(helper,Process.GetCurrentProcess().Id+" \""+app+"\" \""+stage+"\" "+token){
                WorkingDirectory=temp,UseShellExecute=false});
            if(proc==null)throw new IOException();
            System.Windows.Application.Current.Shutdown();
        }catch{Note("无法确认发布包、备份或启动更新器。未替换当前程序。");}
        finally{checkingUpdate=false;}
    }
}
