using WenXian.Sim;
using static WenXian.Sim.World;

static class ProgressionTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(418,0,rules,new(rules.Default){["visitors"]=0,["insight"]=0});
        World Round(World sim)=>Storage.Decode(Storage.Encode(sim),rules);
        static bool Near(double a,double b)=>Math.Abs(a-b)<1e-10*Math.Max(1,b);
        var w=New();var p=w.SpawnOnLand(0,new BirthPlan{Roots=1});
        double baseRate=w.Rate(p),scale=1,spirit=0;
        check(p.Sword==0&&p.Boat==0&&p.Spirit==0&&w.Stats(p)==new BaseStats(100,1,1,1,0),"initial qi resources and attributes");
        check(w.CanAttackWith(p,AttackKind.Artifact)&&w.CanAttackWith(p,AttackKind.Talisman)&&
            !w.CanAttackWith(p,AttackKind.Spell)&&!w.CanAttackWith(p,AttackKind.Wolves)&&!w.CanAttackWith(p,AttackKind.Melee),"qi attack methods");
        double[] growth=[1.5,2,3,5],mana=[0,1.1,1.3,2],advance=[11,22,44,300],cost=[1000,10000,110000,1430000],rates=[1,4,8,20];
        for(int rank=0;rank<4;rank++){
            int count=rank==0?10:4;
            check(w.Need(p)==cost[rank]&&Near(w.Rate(p),baseRate*rates[rank]),"full XP threshold and conversion "+rank);
            for(int i=0;i<count;i++){
                double boundary=i*cost[rank]/count;
                if(i>0){
                    p.Xp=boundary-.001;
                    check(w.Stage(p)==i,"just below "+rank+"/"+(i+1));
                    scale*=growth[rank];spirit*=mana[rank];
                }
                p.Xp=boundary;
                var s=w.Stats(p);
                check(w.Stage(p)==i+1&&Near(s.Health,scale*100)&&Near(s.Damage,scale)&&Near(s.Defense,scale)&&
                    Near(s.Stamina,scale)&&Near(s.Spirit,spirit)&&w.StageTarget(p)==(i+1)*cost[rank]/count,
                    "multiplicative stats "+w.RealmName(p));
            }
            w.Observe(p,new MindFrame());
            check(w.RealmName(p).EndsWith("圆满")&&p.Xp<w.Need(p),"final stage distinct from full XP "+rank);
            p.Xp=w.Need(p);w.Promote(p,true);
            scale*=advance[rank];spirit=rank switch{0=>100,1=>spirit*3,2=>spirit*10,_=>spirit*300};
            check(p.Rank==rank+1&&w.Stage(p)==1&&Near(w.Stats(p).Damage,scale)&&Near(p.Spirit,spirit),"large breakthrough "+rank);
        }
        check(w.RealmName(p)=="化神"&&Near(w.Stats(p).Health,331569361406250)&&Near(p.Spirit,21054290.4)&&
            w.Rate(p)==0&&w.Range(p)==int.MaxValue&&Storage.Hash(w)==Storage.Hash(Round(w)),"peak precision and roundtrip");
        foreach(var path in new[]{Discipline.Spell,Discipline.Spirit,Discipline.Body}){
            w=New();p=w.SpawnOnLand(0,new BirthPlan{Roots=1});p.Stones=250;
            check(w.PlanPath(p,path)&&p.Path==Discipline.None&&!w.CanLearn(p,path)&&w.BuyPills(p),"reserve path before pill "+path);
            var other=Round(w);w.Advance(5*Year);other.Advance(5*Year);
            check(p.Path==path&&p.PlannedPath==Discipline.None&&!w.PlanPath(p,Discipline.None)&&
                p.History.Count(h=>h.Type==Deed.Discipline)==1&&Near(w.Stats(p).Damage,Math.Pow(1.5,9)*11)&&Storage.Hash(w)==Storage.Hash(other),
                "pill bypass gets full foundation stats and one discipline "+path);
            check(w.CanLearn(p,path)&&w.CanLearn(p,Discipline.None)&&w.CanLearn(p,Discipline.Spell,true)==(path!=Discipline.Body)&&
                w.CanLearn(p,Discipline.Spell)==(path==Discipline.Spell)&&w.CanAttackWith(p,AttackKind.Wolves)==(path==Discipline.Spirit)&&
                w.CanAttackWith(p,AttackKind.Melee)==(path==Discipline.Body),"cross-school and attack restrictions "+path);
            p.Act=Work.Meditate;p.Until=w.Tick+Year;p.Xp=2499.99;w.Advance(Month);
            check(w.Stage(p)==2&&Near(p.Spirit,110),"meditation opens next spirit tier "+path);
        }
        w=New();
        var chosen=Enumerable.Range(0,90).Select(i=>{var a=w.SpawnOnLand();w.Promote(a,true);return a.Path;}).Distinct().ToArray();
        check(chosen.Length==3&&!chosen.Contains(Discipline.None),"all three paths chosen without player intervention");
        p=w.People[0];p.Spirit=10000;
        try{Round(w);throw new Exception("excess spirit");}catch(InvalidDataException){check(true,"excess spirit rejected");}
        foreach(int rank in new[]{0,1,2,3}){
            int limit=rank switch{2=>400,3=>900,_=>100};
            for(int off=0;off<=1;off++){
                const int width=960,height=48,start=width*24+10;
                int end=start+limit+off;
                var cells=new byte[width*height];cells[start]=cells[end]=(byte)Ground.Grass;
                var map=new Region{Name="中州",Width=width,Height=height,Cells=cells,Wild=true};
                var sim=new World(524,0,rules,maps:[map]);var a=sim.SpawnAt(0,start);
                for(int r=0;r<rank;r++)sim.Promote(a,true);
                if(rank==0)sim.GiveSword(a);
                if(rank==1)sim.GiveBoat(a);
                a.Spirit=a.Stones=0;
                bool ok=sim.Send(a,sim.Locate(0,end),false);
                check(ok==(off==0)&&(!ok||a.Mode==(rank==0?Way.Sword:rank==1?Way.Boat:Way.Escape))&&
                    a.Spirit==0&&a.Stones==0&&Storage.Hash(sim)==Storage.Hash(Round(sim)),"flight boundary "+rank+" / "+(limit+off));
            }
        }
        var land=new Region{Name="中州",Width=80,Height=48,Cells=Enumerable.Repeat((byte)Ground.Grass,80*48).ToArray(),Wild=true};
        w=new World(1,0,rules,maps:[land,Region.Generate(4,1,64,64)]);p=w.SpawnAt(0,800);
        int near=w.Locate(0,818),far=w.Locate(0,819),remote=w.LandSpot(1);
        check(w.Distance(p.Site,near)==18&&w.Distance(p.Site,far)==19&&w.CanMessage(p,near)&&!w.CanMessage(p,far),"qi messages include 18 but exclude 19");
        w.Promote(p,true);check(w.CanMessage(p,far)&&!w.CanMessage(p,remote),"foundation messages cover same island only");
        w.Promote(p,true);check(w.CanFly(p,remote)&&!w.CanMessage(p,remote),"core flight and messages have independent ranges");
        w.Promote(p,true);check(w.CanMessage(p,remote),"nascent soul cross-world message");
        w.Promote(p,true);check(w.CanMessage(p,remote),"transformation cross-world message");
    }
}

