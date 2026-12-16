namespace Helix.Core.Sense;

// Short local timeline. No paths, document titles, clipboard text or screenshots.
public enum SenseEvent { Switch, Pause, Resume, Course, Copy, Return, Interrupted, Continued }
public sealed class SenseWindow
{
    private readonly Queue<(DateTime At,SenseEvent Kind)> samples=new();
    public void Clear()=>samples.Clear();
    private void Trim(DateTime now){
        while(samples.Count>0 && (now-samples.Peek().At>=TimeSpan.FromMinutes(15) || now<samples.Peek().At))samples.Dequeue();
    }
    public void Add(SenseEvent kind,DateTime now){
        Trim(now);
        if(samples.Count>0 && samples.Last().Kind==kind && (now-samples.Last().At).TotalMilliseconds<650)return;
        samples.Enqueue((now,kind));
        while(samples.Count>512)samples.Dequeue();
    }
    public int Count(SenseEvent kind,DateTime now){
        Trim(now);return samples.Count(s=>s.Kind==kind);
    }
    public string Summary(DateTime now){
        Trim(now);
        if(samples.Count==0)return "";
        string[] names={"切窗","暂停","播放恢复","新增课件","复制","接力返回","清单中断","重回清单"};
        var totals=string.Join("、",samples.GroupBy(s=>s.Kind).Select(g=>names[(int)g.Key]+g.Count()+"次"));
        var tail=string.Join("→",samples.Skip(Math.Max(0,samples.Count-5)).Select(s=>names[(int)s.Kind]));
        return $"近15分钟 · {totals}。最近顺序：{tail}";
    }
    public string Candidate(DateTime now){
        Trim(now);
        if(samples.Count==0 || (now-samples.Last().At).TotalMinutes>2)return "";
        if(Count(SenseEvent.Continued,now)>0 && samples.Last().Kind==SenseEvent.Continued)return "续接";
        if(Count(SenseEvent.Pause,now)>=2 && (Count(SenseEvent.Switch,now)>=4 || Count(SenseEvent.Course,now)>0))return "复述";
        if(Count(SenseEvent.Course,now)>0 && Count(SenseEvent.Switch,now)>=4)return "整理";
        return "";
    }
}
