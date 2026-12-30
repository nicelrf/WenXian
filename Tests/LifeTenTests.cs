using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckLifeTen(Rules schema,Action<bool,string> check){
        int seed=Enumerable.Range(1,100).First(n=>!Female(n,1)&&Female(n,2));
        var preset=new Dictionary<string,double>(schema.Default){
            ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["sparRate"]=0,["plunder"]=100,["risk"]=0
        };
        World New()=>new(seed,0,schema,new(preset),[Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray())]);
        World Round(World state)=>Storage.Decode(Storage.Encode(state),schema);
        var names=Enumerable.Range(1,10000).Select(n=>NameOf(n,seed)).ToArray();
        var pool=names.Select(SurnameOf).Distinct().ToArray();
        Console.WriteLine($"10000 names / {pool.Length} surnames / single {names.Count(s=>s.Length-SurnameOf(s).Length==1)} / e.g. {string.Join("、",names.Take(24))}");
        check(pool.Length>450&&pool.Contains("赵")&&pool.Contains("欧阳")&&pool.Contains("上官"),"single and compound names drawn from the classical surname list");
        check(names.Count(s=>s.Length==2)>1500&&names.Count(s=>s.Length==3&&s[1]=='小')>500&&
            names.Count(s=>s.Length==3&&s[1]==s[2])>500&&names.Count(s=>s.Length==4)>150,"single, doubled, Xiao and compound name styles");
        var w=New();
        const int cell=32*64+32;
        Actor At()=>w.SpawnAt(0,cell);
        var a=w.SpawnAt(0,cell,new BirthPlan{Name="欧阳云"});var b=At();var stranger=At();
        int site=a.Site;
        w.Promote(a,true);
        var cave=w.Caves[site]=new Cave{Site=site,Level=3};
        w.Maps[0].OccupiedPlots.Add(cell);w.Own(a,cave,"自辟洞府");
        w.Link(a,b);w.Link(b,a);
        w.Marry(a,b,true);w.Marry(b,a);
        foreach(var p in w.People)w.Set(p,Rest,30*Year,"休息");
        w.Advance(1);
        var child=w.NewChild(a,b);
        check(SurnameOf(child.Name)=="欧阳"&&a.Name=="欧阳云","custom name unchanged and compound surname inherited intact");
        check(w.CaveAccess(b,cave)&&w.CaveAccess(child,cave)&&!w.CaveAccess(stranger,cave),"cave access follows immediate family");
        w.Advance(child.MatureAt-w.Tick);
        var family=new[]{a,b,child};
        foreach(var p in family){p.Shop.Next=w.Tick+Year;w.Set(p,Meditate,3*Month,"一家同修");}
        var spots=family.Select(p=>w.IndoorAt(p)).ToArray();
        check(spots.All(x=>x?.Site==site)&&spots.Select(x=>w.IndoorPoint(x!.Value)).Distinct().Count()==3&&
            w.IndoorAt(stranger)==null,"family members have three independent indoor seats, outsider remains outdoors");
        check(family.All(p=>w.Efficiency(p)==.9)&&b.Cave<0&&child.Cave<0,"all receive the same level-three cave bonus without transferring title");
        var xp=family.Select(p=>p.Xp).ToArray();
        var copy=Round(w);
        w.Advance(Month);copy.Advance(Month);
        check(family.Select((p,i)=>p.Xp>xp[i]).All(x=>x)&&Storage.Hash(copy)==Storage.Hash(w),"all three cultivate during the same month including after reload");
        check(w.Relinquish(a,stranger)&&family.All(p=>!w.CaveAccess(p,cave)),"access to the former family cave ends on transfer");
        w=New();a=At();b=At();w.Link(a,b);w.Link(b,a);w.Marry(a,b,true);w.Marry(b,a);
        w.Set(a,Rest,Year,"休息");w.Set(b,Rest,Year,"休息");w.Advance(1);
        child=w.NewChild(a,b);child.Pastime=Pastime.Play;
        w.Advance(1);
        var fixedFoot=w.Where(child);var m=w.Maps[0];
        var passer=w.SpawnAt(0,m.CellAt(fixedFoot.X-64,fixedFoot.Y));
        check(w.GuideWalk(passer,0,m.CellAt(fixedFoot.X+64,fixedFoot.Y))=="","passer heads towards a playing child");
        bool stable=true;
        for(int t=0;t<42;t++){
            w.Advance(1);
            stable&=w.WalkingNow(child)&&w.Where(child)==fixedFoot;
        }
        check(stable,"a playing child's feet remain fixed as a walker approaches");
        w=New();a=At();b=At();stranger=At();
        w.Set(b,Meditate,Year,"打坐");
        check(w.BeginTalk(a,b,Month)&&w.PairedTalk(a,b)&&!w.BeginTalk(stranger,b,Month),"both turn to the same conversation, no third-party double booking");
        copy=Round(w);w.Advance(Month);copy.Advance(Month);
        check(new[]{a,b}.All(p=>p.History.Count(h=>h.Type==Deed.Meet)==1)&&Storage.Hash(copy)==Storage.Hash(w),"paired talk restores, records and rewards exactly once");
        check(!w.BeginTalk(stranger,b,Month),"observer cannot bypass a listener's talk cooldown");
        w=New();a=At();b=At();stranger=At();w.BeginTalk(b,a,Month);
        w.Set(a,Rest,Year,"中断测试");
        check(a.TalkWith==0&&b.TalkWith==0&&b.Act==Rest&&!b.History.Any(h=>h.Type==Deed.Meet),"interruption releases both without fabricated success");
        check(!w.BeginTalk(stranger,b,Month),"interrupted listener gets the normal postponement");
        w.Set(b,Rest,Year,"等待");w.Set(stranger,Rest,Year,"等待");
        w.Advance(w.I("mindDelay")*Month);
        check(w.BeginTalk(b,a,Month),"available again for a later conversation");
        w.Die(a,"寿元已尽");
        check(b.TalkWith==0&&b.Act==Rest,"death releases the other participant");
        w=New();a=At();b=At();w.Advance(1);
        b.Stones=300;a.NatureIds=[HeartId("善良")];
        check(!w.SeekPlunder(a),"a kind passer-by does not start a robbery even at maximum encounter probability");
        a.NatureIds=[HeartId("残暴")];
        w.Link(a,b).Like=90;
        check(!w.SeekPlunder(a),"no robbery against a friend");
        w.Link(a,b).Like=0;
        check(w.SeekPlunder(a)&&a.Encounter is {Motive:DuelMotive.Wealth,Guided:false},"autonomous predatory encounter without player orders");
        w=New();a=At();
        double speed=w.WalkingPace(a)*w.PaceRatio(Gait.Run);
        check(w.AirSpeed(a,Way.Sword)==speed&&w.AirSpeed(a,Way.Boat)==speed&&w.AirSpeed(a,Way.Escape)>speed,"starter sword and boat follow running speed, escape remains fast");
    }
}
