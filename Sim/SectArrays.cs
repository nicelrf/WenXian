using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed class SectArray {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Rooted;
    // Positions are local map cells, not addresses. Only an actual order registers a site.
    public int Grade,MaxHp,Months,Project,BuildingMask;
    public int[] Hp=new int[4],Nodes=[],Outer=[];
    public long[] HitAt=[-100,-100,-100,-100];
    [JsonIgnore] public int Alive=>(Hp[0]>0?1:0)+(Hp[1]>0?1:0)+(Hp[2]>0?1:0)+(Hp[3]>0?1:0);
    [JsonIgnore] public double Yield=>Alive==0?1:(Grade==10?1.15:1.04+Grade*.01)+(Rooted?.05:0);
}
public sealed partial class Sect {
    public int SquareRadius;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SectArray? Formation;
}
public sealed partial class World {
    public static readonly string[] ArrayCompass=["西北","东北","东南","西南"];
    public bool ArrayActive(Sect s)=>s.Formation is {Alive:>0,Nodes.Length:4}&&
        Campaigns.Any(c=>c.Attacker==s.Id||c.Defender==s.Id);
    public bool InSquare(Sect s,int cell){
        int center=Cell(s.Site),w=Maps[Area[s.Site]].Width;
        return cell>=0&&Math.Abs(center%w-cell%w)<=s.SquareRadius&&Math.Abs(center/w-cell/w)<=s.SquareRadius;
    }
    // Survey the entire next ring before granting it. Preserve existing deeds and
    // shared mine/cave titles; they never move a corner of the protective square.
    void ClaimSquare(Sect s,int requested){
        bool established=Exists(s);
        if(established&&WarOf(s)!=null)return;
        int map=Area[s.Site],center=Cell(s.Site);
        var m=Maps[map];
        int w=m.Width,x=center%w,y=center/w;
        int limit=Math.Min(requested,Math.Min(Math.Min(x,w-1-x),Math.Min(y,m.Height-1-y)));
        if(limit<=s.SquareRadius&&established)return;
        var neighbors=Sects.Values.Where(q=>q!=s&&Area[q.Site]==map).ToArray();
        bool Block(int cell){
            // A purchased plot is a title. It cannot push a ward into a neighbouring square.
            foreach(var q in neighbors)if(InSquare(q,cell)){
                if(!s.Land.Contains(cell)&&q.Land.Contains(cell))s.Claims.Add(cell);
                return true;
            }
            if(s.Land.Contains(cell))return false;
            if(m.MeetReserve?.Contains(cell)==true)return true;
            foreach(var q in neighbors)if(q.Land.Contains(cell)){
                s.Claims.Add(cell);return true;
            }
            return false;
        }
        int accepted=established?s.SquareRadius:-1;
        for(int r=established?accepted+1:0;r<=limit;r++){
            bool blocked=false;
            for(int j=-r;j<=r;j++){
                blocked|=Block(center-r*w+j)|Block(center+r*w+j);
                if(Math.Abs(j)<r)blocked|=Block(center+j*w-r)|Block(center+j*w+r);
            }
            if(blocked){
                // Initial negotiations still include occupied parcels in the requested grant.
                if(!established)foreach(var q in neighbors)foreach(int k in q.Land)
                    if(Math.Abs(k%w-x)<=limit&&Math.Abs(k/w-y)<=limit)s.Claims.Add(k);
                break;
            }
            accepted=r;
        }
        if(accepted<0||established&&accepted<=s.SquareRadius)return;
        if(s.Formation!=null&&!SiteArray(s,accepted,s.Formation))return;
        s.SquareRadius=accepted;
        for(int j=-accepted;j<=accepted;j++){
            int first=center+j*w-accepted,last=first+2*accepted;
            for(int k=first>>6;k<=last>>6;k++){
                ulong mask=ulong.MaxValue;
                if(k==(first>>6))mask<<=first&63;
                if(k==(last>>6))mask&=ulong.MaxValue>>(63-(last&63));
                s.Land.Include(k,mask);s.Claims.Exclude(k,mask);
            }
        }
        if(established)PruneFairs();
    }
    internal bool SiteArray(Sect s,int radius,SectArray f,bool terrainChanged=false){
        if(radius<1)return false;
        int map=Area[s.Site],center=Cell(s.Site);var m=Maps[map];
        int w=m.Width,cx=center%w,cy=center/w;
        int[] nodes=new int[4],outer=new int[4];
        bool Open(int k)=>m.OpenGround(k)&&!m.OccupiedPlots.Contains(k)&&m.MeetReserve?.Contains(k)!=true;
        for(int corner=0;corner<4;corner++){
            int dx=corner is 0 or 3?-1:1,dy=corner<2?-1:1;
            bool found=false;
            for(int shift=0;shift<radius&&!found;shift++)for(int side=0;side<2;side++){
                int x=cx+dx*(radius-(side==0?shift:0)),y=cy+dy*(radius-(side==1?shift:0));
                if((uint)x>=w||(uint)y>=m.Height)continue;
                int k=x+w*y,outside=m.Adjacent(k,side==0?(dy<0?2:3):(dx<0?0:1));
                if(k<0||outside<0||!Open(k)||!Open(outside)||m.Land(center)&&!m.Connected(center,k))continue;
                var a=m.Point(k);var b=m.Point(outside);
                if(!GroundClear(map,a.X,a.Y,b.X,b.Y))continue;
                nodes[corner]=k;outer[corner]=outside;found=true;break;
            }
            if(!found){
                if(!terrainChanged)return false;
                // A terrain edit can erase an entire bank. Keep the ruin and the
                // other three independent positions instead of an invulnerable post.
                nodes[corner]=f.Nodes[corner];outer[corner]=f.Outer[corner];
                if(f.Hp[corner]>0){
                    f.Hp[corner]=0;
                    CourtEvent(s,s.Name+ArrayCompass[corner]+"阵角地形尽毁，聚灵装置损毁",s.Leader);
                }
            }
        }
        f.Nodes=nodes;f.Outer=outer;
        return true;
    }
    public double ArrayCultivation(Actor p){
        if(p.Site!=p.Home||p.Act!=Work.Meditate||MemberOf(p) is not {Formation:{Alive:>0} f} s||
            Area[s.Site]!=Area[p.Site]||!InSquare(s,Cell(p.Site)))return 1;
        return InResidence(p)||p.Cave==p.Site&&IndoorAt(p) is {Room:null}?f.Yield:1;
    }
    public double ArrayReduction(Sect s)=>ArrayActive(s)?s.Formation!.Grade*C("arrayGuard")*s.Formation.Alive/400:0;
    internal void ArrayMonth(Sect s){
        if(!s.WildCourt||s.ArrayLibrary.Count==0)return;
        PayArrayDues(s);
        if(s.Declining||s.Leader==0||WarOf(s)!=null||!s.Has(Hall.Store))return;
        var f=s.Formation;
        if(f is {Grade:>0}){
            int step=(f.MaxHp+9)/10;
            for(int i=0;i<4;i++)if(f.Hp[i]>0&&f.Hp[i]<f.MaxHp){
                int cost=Math.Min(f.Grade,(int)Math.Min(Surplus(s),int.MaxValue));
                if(cost==0)break;
                f.Hp[i]=Math.Min(f.MaxHp,f.Hp[i]+Math.Max(1,step*cost/f.Grade));
                s.Stones-=cost;PostVault(s,-cost,"修复"+ArrayCompass[i]+"聚灵装置");
            }
        }
        if(f is {Project:>0}){
            if(--f.Months>0)return;
            if(!SiteArray(s,s.SquareRadius,f)){f.Months=1;return;}
            int previous=f.Grade;
            if(!f.Rooted&&Get(s.Leader) is {} leader){
                bool fromStock=SpendMountainGood(s.Stock,Medicine.WoodHeart,"宗门布阵");
                if(fromStock||AtSect(leader,s)&&SpendMountainGood(leader.Bag,Medicine.WoodHeart,"宗门布阵")){
                    f.Rooted=true;RefreshOffers(leader);
                    CourtEvent(s,s.Name+(fromStock?"取库中":"由宗主捐出")+"万年青木心培育阵心，聚灵增益提高五个百分点",s.Leader);
                }
            }
            if(f.Project!=f.Grade){f.Grade=f.Project;f.MaxHp=f.Grade*I("arrayLife");}
            for(int i=0;i<4;i++)if((f.BuildingMask&(1<<i))!=0)f.Hp[i]=f.MaxHp;
            f.Project=f.BuildingMask=0;
            CourtEvent(s,s.Name+"建成"+f.Grade+"阶宗门大阵，现存装置"+f.Alive+"座",s.Leader);
            if(previous!=f.Grade&&Get(s.Leader) is {} chief)
                LifeEvent(chief,Deed.Membership,$"任{s.Name}宗主期间，{f.Grade}阶山门大阵落成，聚灵装置共{f.Alive}座",
                    "大阵终于布成。守山的人多了一道依仗。");
            return;
        }
        if(!s.Has(Hall.Library))return;
        int grade=f?.Grade??0,mask=0;
        if(f!=null)for(int j=0;j<4;j++)if(f.Hp[j]==0)mask|=1<<j;
        long free=Surplus(s);
        int price=I("arrayBuild"),target=s.ArrayLibrary.Keys.LastOrDefault(k=>k>grade&&price*k<=free);
        int amount;
        if(target>0){amount=price*target;mask=15;}
        else if(mask!=0&&grade>0){
            target=grade;amount=(price*target*(4-f!.Alive)+3)/4;
            if(amount>free)return;
        }else return;
        f??=new();
        if(!SiteArray(s,s.SquareRadius,f))return;
        s.Formation=f;
        f.Months=12;f.Project=target;f.BuildingMask=mask;
        s.Stones-=amount;PostVault(s,-amount,"布设"+target+"阶宗门大阵",s.Leader);
        CourtEvent(s,s.Name+"动工布设"+target+"阶大阵，工期一年",s.Leader);
    }
    internal void ValidateArrays(){
        static void Check(bool ok){if(!ok)throw new InvalidDataException("阵法书、献书欠款或聚灵装置异常");}
        var volumes=new Dictionary<int,ArrayBook>();
        void Book(ArrayBook v){
            Check(v.WorkId>0&&v.WorkId<=ArraySeq&&v.Author>0&&v.Author<=Seq&&v.Grade is >=1 and <=10&&
                !string.IsNullOrEmpty(v.By)&&(!v.Copy||v.Copied)&&volumes.TryAdd(v.ProductId,v));
        }
        void Bag(Satchel b){if(b.Arrays!=null)foreach(var v in b.Arrays)Book(v);}
        Check(ArraySeq>=0&&ArrayYear<=Tick/Year);
        foreach(var p in People)Bag(p.Bag);
        foreach(var list in Estates.Values)foreach(var e in list)Bag(e.Bag);
        foreach(var s in Sects.Values){
            Bag(s.Stock);foreach(var e in s.InTransit)Bag(e.Bag);
            foreach(var (g,e) in s.ArrayLibrary){
                Book(e.Book);
                Check(g==e.Book.Grade&&e.Book.Copy&&e.Due>=0&&e.Due<=e.Book.Price&&(e.Due==0||Get(e.Creditor)!=null));
            }
            if(s.Formation is not {} a)continue;
            var m=Maps[Area[s.Site]];
            Check(a.Grade is >=0 and <=10&&a.Project is >=0 and <=10&&a.Months is >=0 and <=12&&
                (a.Grade>0?a.MaxHp>0:a.Project>0&&a.MaxHp==0)&&
                (a.Project==0?a.BuildingMask==0:a.BuildingMask is >0 and <=15&&s.ArrayLibrary.ContainsKey(a.Project))&&
                (a.Project==0)==(a.Months==0)&&a.Hp.Length==4&&a.HitAt.Length==4&&a.Nodes.Length==4&&a.Outer.Length==4&&
                a.Nodes.Distinct().Count()==4&&a.Nodes.All(k=>InSquare(s,k))&&a.Outer.All(k=>!InSquare(s,k))&&a.Nodes.Concat(a.Outer).All(k=>(uint)k<m.Cells.Length)&&a.Hp.All(h=>h>=0&&h<=a.MaxHp));
        }
        foreach(var v in volumes.Values)if(v.Copy&&volumes.TryGetValue(-2*v.WorkId,out var owner))
            Check(owner.Copied&&owner.Grade==v.Grade&&owner.Author==v.Author&&owner.By==v.By);
    }
}
