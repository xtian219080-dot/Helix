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

    public bool Change(string op,string text,string agent)
    {
        if(Log.Count>=100 || text.Length>4000 || agent.Length>100)return false;
        switch(op){
            case "plan" when text.Length>0 && (Status=="待梳理" || Status=="待接力" || Status=="需改进"):
                Plan=text; Agent=agent; Status="待接力";break;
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
