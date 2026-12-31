using System.Text.Json.Serialization;
using static WenXian.Sim.Medicine;

namespace WenXian.Sim;

// Source is the last person to pass on the information. The original date
// and ripening estimate survive retellings. Source zero means a direct sighting.
public readonly record struct HerbNote(int Map,int Cell,int Kind,long Seen,long Ripe,int Source);

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<HerbNote>? HerbNotes;
}

public sealed partial class World {
    const int HerbMemory=10,HerbLifetime=5*Year;
    readonly List<HerbSpot> passingHerbs=[];

    public void KnownHerbNotes(Actor p,List<HerbNote> result){
        result.Clear();
        if(p.HerbNotes!=null)foreach(var n in p.HerbNotes)
            if(Tick-n.Seen<HerbLifetime)result.Add(n);
    }
    bool ValidHerbMemory(Actor p){
        if(p.HerbNotes==null)return true;
        if(p.Child||p.HerbNotes.Count>HerbMemory)return false;
        long seen=Tick;
        for(int i=0;i<p.HerbNotes.Count;i++){
            var n=p.HerbNotes[i];
            if((uint)n.Map>=Maps.Length||(uint)n.Cell>=Maps[n.Map].Cells.Length||(uint)n.Kind>=Bone||
               n.Kind==WildLotus&&!WildHerbs(n.Map)||n.Source<0||n.Source>Seq||n.Source==p.Id||
               n.Seen<0||n.Seen>seen||n.Ripe<0||n.Ripe>n.Seen+20*Year)return false;
            for(int j=0;j<i;j++)
                if(p.HerbNotes[j].Map==n.Map&&p.HerbNotes[j].Cell==n.Cell)return false;
            seen=n.Seen;
        }
        return true;
    }
    bool KeepHerbNote(Actor p,HerbNote n){
        if(p.Child||Tick-n.Seen>=HerbLifetime)return false;
        var notes=p.HerbNotes??=new(4);
        int at=0;
        for(int i=0;i<notes.Count;i++){
            var old=notes[i];
            if(old.Map==n.Map&&old.Cell==n.Cell){
                if(old.Seen>n.Seen||old.Seen==n.Seen&&
                    (n.Source!=0||old.Source==0&&old.Ripe==n.Ripe&&old.Kind==n.Kind))return false;
                notes.RemoveAt(i);break;
            }
        }
        while(at<notes.Count&&notes[at].Seen>n.Seen)at++;
        notes.Insert(at,n);
        if(notes.Count<=HerbMemory)return true;
        // Prefer the most recent note of each species to many common duplicates.
        int mask=0,drop=HerbMemory;
        for(int i=0;i<notes.Count;i++){
            int bit=1<<notes[i].Kind;
            if((mask&bit)!=0)drop=i;
            mask|=bit;
        }
        notes.RemoveAt(drop);
        return drop!=at;
    }
    void RememberHerb(Actor p,HerbSpot h)=>KeepHerbNote(p,new(h.Map,h.Cell,h.Kind,Tick,h.Ripe,0));

    // Only the owner thread records observations. Neither the map nor a UI
    // lookup creates a sighting. Include the empty patch after a harvest.
    void ReadHerbGround(Actor p,int map,int center,int radius,List<HerbSpot> spots){
        NearbyHerbs(map,center,radius,spots,readyOnly:false);
        RecordHerbGround(p,map,center,radius,spots);
    }
    void RecordHerbGround(Actor p,int map,int center,int radius,List<HerbSpot> spots){
        var m=Maps[map];
        if(p.HerbNotes is {} list){
            for(int i=list.Count-1;i>=0;i--){
                var n=list[i];
                if(Tick-n.Seen>=HerbLifetime){list.RemoveAt(i);continue;}
                if(n.Map!=map||m.DistanceSquared(n.Cell,center)>radius*radius)continue;
                bool remains=false;
                foreach(var h in spots)if(h.Cell==n.Cell){remains=true;break;}
                if(!remains)list.RemoveAt(i);
            }
        }
        for(int i=spots.Count-1;i>=0;i--)RememberHerb(p,spots[i]);
    }
    internal void ObserveLocalHerbs(Actor p){
        if(!Wild||p.Child||p.InRealm||p.CrossingId!=0)return;
        int map=OnMap(p);
        if(map<0)return;
        int here=ActualCell(p);
        if(here>=0)ReadHerbGround(p,map,here,Math.Min(8,HerbRange(p)),passingHerbs);
    }

    // Willingness is resolved by the meeting. Only one useful tip is exchanged
    // in each direction, never an invitation or an update from the faraway plot.
    internal bool TellHerbs(Actor source,Actor listener){
        if(source==listener||source.Site!=listener.Site||source.Moving||listener.Moving||
           source.HerbNotes is not {Count:>0} tips||!HasKit(source)||!HasKit(listener)||
           Shuns(source,listener.Id)||Shuns(listener,source.Id))return false;
        HerbNote? best=null;
        int score=int.MinValue;
        foreach(var n in tips){
            if(Tick-n.Seen>=HerbLifetime||n.Source==listener.Id)continue;
            bool known=false;
            if(listener.HerbNotes!=null)foreach(var old in listener.HerbNotes){
                if(n.Map==old.Map&&n.Cell==old.Cell&&old.Seen>=n.Seen){known=true;break;}
            }
            if(known)continue;
            int priority=(NeedsDrug(listener,n.Kind)?20:0)+(n.Map==Area[listener.Site]?4:0)+
                (n.Ripe<=Tick?2:0)+(n.Source==0?1:0);
            if(priority>score){score=priority;best=n;}
        }
        if(best is not {} report||!KeepHerbNote(listener,report with{Source=source.Id}))return false;
        if(NeedsDrug(listener,report.Kind)){
            string name=Medicine.Names[report.Kind];
            listener.Shop.Note(Tick,"向"+source.Name+"打听到"+name+"的生处");
            if(NeedsRestoring(listener)||listener.InjuryUntil>Tick){
                string where=CellLabel(report.Map,report.Cell,GeoAt(report.Map,report.Cell)?.Name??"");
                FactOf(listener,Deed.Counsel,$"从{source.Name}处听闻所需的{name}可能生在{where}一带",
                    source.Id,personal:true,tag:FactTag.Routine);
                Think(listener,$"{source.Name}说那里或许有{name}。若真能采到，调养总算有了着落。");
            }
        }
        return true;
    }
    void ExchangeHerbNews(Actor speaker,Actor listener){
        if(speaker.HerbNotes is not {Count:>0}||speaker.Child||listener.Child||
            IsPossessed(speaker)||IsPossessed(listener))return;
        bool family=ImmediateKin(speaker,listener.Id);
        bool close=Friendly(speaker,listener);
        bool fellow=MemberOf(speaker) is {} s&&MemberOf(listener)==s;
        int like=speaker.Affinity(listener.Id);
        if(!close&&!fellow&&like<0)return;
        var n=BehaviorNature(speaker);
        double kindness=.36*(n.Giving-50)+.22*(n.Candor-50)+.22*(n.Trust-50)+
            (NeedsRestoring(listener) ? .35*(n.Mercy-50) : 0)+(family ? .25*(n.Family-50) : 0);
        double rate=(close?65:fellow?48:14)+Math.Clamp(like,-100,100)*.20+
            BlendNature(.18*(speaker.Values[7]-50),kindness);
        if(IdentityRoll(Seed^speaker.Id,listener.Id,unchecked(514377+(int)(Tick/Month)))%100<rate)
            TellHerbs(speaker,listener);
    }
}
