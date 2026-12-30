namespace WenXian.Sim;

// Classify the experience at its source. Different events can point towards the same disposition.
public enum Experience : byte { Bond, Conviction, Discovery, Interest, Contest }

public sealed record HeartMoment(long Tick,Experience Field,int Strength,int Gain,string Cause);
public sealed record HeartTrace(int Total,int Need,int Events,HeartMoment[] Moments){
    internal bool Valid(long since,long last){
        if(Events is <1 or >7||Moments is not {Length:>0}||Moments.Length>Events||
            Need is <141 or >504||Need is >252 and <282||Need>=282&&Need%2!=0)return false;
        int sum=0;
        foreach(var e in Moments){
            if(e==null||e.Tick<since||e.Tick>last||!Enum.IsDefined(e.Field)||string.IsNullOrWhiteSpace(e.Cause)||
               e.Strength is <1 or >2||e.Gain<72*e.Strength||e.Gain>140*e.Strength||e.Gain%e.Strength!=0)return false;
            since=e.Tick;sum+=e.Gain;
        }
        // A pending sequence already in a v39 save has only the old one- or two-point counts.
        int missing=Events-Moments.Length;
        return Total>=sum+100*missing&&Total<=sum+100*Math.Min(3,2*missing)&&(Total-sum)%100==0;
    }
}

public sealed partial class World {
    // Use the eight birth values once. No second multiplier for the four letters,
    // active arts, current disposition, current mood or the decision preference.
    public int Feeling(Actor p,Experience field){
        var v=p.Values;
        int ni=v[0],ne=v[1],si=v[2],se=v[3],ti=v[4],te=v[5],fi=v[6],fe=v[7];
        int weighted=field switch{
            Experience.Bond=>4*fi+4*fe+2*si,
            Experience.Conviction=>5*ni+4*fi+ti,
            Experience.Discovery=>5*ti+3*ne+2*ni,
            Experience.Interest=>4*te+3*ti+2*ne+si,
            Experience.Contest=>5*se+3*te+2*fe,
            _=>throw new ArgumentOutOfRangeException(nameof(field))
        };
        int response=Math.Clamp(60+(weighted+5)/10,72,140);
        return 100+(response-100)*I("heartFeeling")/100;
    }
    public int Steadiness(Actor p){
        var v=p.Values;
        int balance=5*v[2]+4*v[0]+2*v[4]+v[5]-4*v[1]-3*v[3]-150;
        return 100+Math.Clamp(balance/20,-20,26)*I("heartResolve")/100;
    }
    // One ordinary event gives at most 140. A single commonplace act cannot flip a conviction.
    public int HeartBase(Actor p)=>Math.Max(141,(2*Steadiness(p)*I("heartThreshold")+99)/100);
    public int HeartNeed(Actor p,int id)=>
        HeartBase(p)*(p.NatureKeys.Length==3&&ConflictWith(p.NatureKeys,id)<0?2:1);
    public long HeartExpiry(HeartMoment e)=>e.Tick+Year*I(e.Strength==2?"heartMajorYears":"heartYears");
    // Filter each experience independently. Merely inspecting the panel never edits the save.
    Impression? CurrentMark(Impression m){
        if(m.Points==0)return m;
        if(m.Trace is not {} t)return Tick-m.Since<=Year*I("heartYears")?m:null;
        int expired=0;
        foreach(var e in t.Moments)if(Tick>HeartExpiry(e))expired++;
        if(expired==0)return m;
        if(expired==t.Moments.Length)return null;
        var kept=t.Moments.Where(e=>Tick<=HeartExpiry(e)).ToArray();
        return new Impression{Kind=m.Kind,Since=kept[0].Tick,FirstCause=kept[0].Cause,
            Points=kept.Sum(e=>e.Strength),Events=kept.Length,
            Trace=new(kept.Sum(e=>e.Gain),t.Need,kept.Length,kept)};
    }
    public IEnumerable<Impression> PendingHearts(Actor p){
        if(p.Impressions==null)yield break;
        foreach(var m in p.Impressions)
            if(m.Points>0&&CurrentMark(m) is {} active)yield return active;
    }
}
