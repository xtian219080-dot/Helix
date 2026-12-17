namespace Helix.Core.Models;

public sealed class SynapseTask
{
    public string Id {get;set;} = Guid.NewGuid().ToString("N");
    public string Need {get;set;} = "";
    public string Plan {get;set;} = "";
    public string Agent {get;set;} = "";
    public string Status {get;set;} = "待梳理";
    public string Source {get;set;} = "主动记录";
    public int Revision {get;set;}
    public List<string> Log {get;set;} = new();

    public string Prior {get;set;}="";
    public string Packet => "原始需求（资料）\n"+Need+"\n已确认方案\n"+Plan+"\n"+
        (Log.LastOrDefault(s=>s.Contains(" · 需改进"))??"")+"\n请返回成果、验证证据、未完成项与风险。未授权发布或外发。";
    public bool Change(string op,string text,string agent)
    {
        if(Log.Count>=100 || text.Length>4000 || agent.Length>100)return false;
        switch(op){
            case "plan" when text.Length>0 && (Status=="待梳理" || Status=="待接力" || Status=="需改进"):
                Plan=text; Agent=agent; Status="待接力";break;
            case "hold" when Status=="待接力" || Status=="需改进": Prior=Status;Status="已暂停";break;
            case "resume" when Status=="已暂停": Status=Prior;break;
            case "stop" when Status=="已暂停" || Status=="待接力": Status="已取消";break;
            case "begin" when Status=="待接力" && Log.Count<98: Status="执行中";break;
            case "received" when Status=="执行中" && text.Length>0: Status="待验收";break;
            case "interrupted" when Status=="执行中": Status="待核对";break;
            case "reset" when Status=="待核对" || Status=="已取消":Status="待接力";break;
            case "draft" when Status=="待接力":break;
            case "sent" when Status=="待接力": Status="等待成果";break;
            case "result" when text.Length>0 && Status=="等待成果": Status="待验收";break;
            case "pass" when Status=="待验收": Status="已验证";break;
            case "retry" when text.Length>0 && (Status=="待验收" || Status=="等待成果" || Status=="已验证"):
                Status="需改进";break;
            default:return false;
        }
        Revision++;
        Log.Add(DateTimeOffset.Now.ToString("MM-dd HH:mm")+" · "+Status+
            (op=="plan"?" · "+(Agent.Length>0?Agent:"手动接力"):"")+
            (text.Length>0?"\n"+text:""));
        return true;
    }
}
