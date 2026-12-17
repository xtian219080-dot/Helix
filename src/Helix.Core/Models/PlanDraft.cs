namespace Helix.Core.Models;

public static class PlanDraft
{
    public static (string Body,string Name) Parse(string response,IEnumerable<string> agents){
        var text=response.Trim().Replace("\r\n","\n").Replace('\r','\n');
        var lines=text.Split(new[]{'\n'},2);
        var first=lines[0].Trim(' ','*','`','\t');
        var agent=agents.FirstOrDefault(x=>string.Equals(x,first,StringComparison.OrdinalIgnoreCase))??"";
        if(agent.Length==0 && first!="手动")return (text,"");
        return (lines.Length>1?lines[1].Trim():"",agent);
    }
}
