using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

namespace WenXian.Sim;
public sealed partial class World {
internal static class DisputeTests {
    public static void Run(Rules schema,Action<bool,string> check,string output){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        World New(int seed=714)=>new(seed,0,schema,new(schema.Default){["risk"]=0,["insight"]=0,["take"]=100},
            [Region.Generate(seed,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);
        World twin;
        (World w,Actor lead,Actor peer) Expedition(int seed,Terms terms,Work force,bool full=false){
            var w=New(seed);
            var maker=w.SpawnAt(0,w.Cell(w.LandSpot())+6);w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            bool breach=terms==Terms.Together&&force==Hoard;
            // The owner is receptive to material decisions. The companion is receptive to both discovery and reconciliation.
            var a=w.SpawnOnLand(0,breach?new BirthPlan{Type=1,NatureIds=[Array.FindIndex(Natures,n=>n.Name=="慷慨")]}:null);
            var b=w.SpawnOnLand(1,breach?new BirthPlan{Type=7,NatureIds=[Array.FindIndex(Natures,n=>n.Name=="坦荡")]}:null);
            a.Friend=b.Id;b.Friend=a.Id;b.Until=10000;
            a.Links[b.Id]=new(){Like=80,Trust=80};b.Links[a.Id]=new(){Like=80,Trust=80};
            a.PreviouslyMet(b);a.ReconsiderRoad=true;w.Attune(a,Keep,2);w.Attune(a,Invite,1);w.Attune(b,Keep,1);w.Attune(a,force,1);
            if(full)for(int i=0;i<3;i++)w.SeedHistoricalArt(b);
            w.Advance(Month);
            var m=a.Invitation??throw new Exception("invitation");a.Invitation=m with{Terms=terms};
            w.Advance(a.Until-w.Tick);w.Advance(a.Invitation!.Meet-w.Tick);
            return(w,a,b);
        }
        var (w,a,b)=Expedition(714,Terms.Together,Share);
        check(w.Laws[0].Holders==2&&a.Act==Share&&a.Mind.Recent[0] is {Choice:Share,Stakes:not null}&&
            a.Mind.Practice[(int)Share]==1&&w.CoolUntil(a,Share)>w.Tick&&Owed(b,a.Id)?.Art==0,
            "real share decision drives law ownership, gratitude, cooldown and history");
        check(w.Laws[0].Lineage[^1] is {Kind:Succession.Shared,Generation:3} shared&&shared.Person==b.Id&&shared.Source==a.Id&&
            w.Laws[0].Lineage[^2].Kind==Succession.Ruin&&Storage.Hash(Round(w))==Storage.Hash(w),
            "joint exploration distinguishes discovery from sharing");
        (w,a,b)=Expedition(714,Terms.Separate,Hoard);
        check(w.Laws[0].Holders==1&&a.Act==Hoard&&b.Ties?.Cases==null&&a.Ties?.Secrets==null,"keeping a law by prior agreement is no betrayal");
        (w,a,b)=Expedition(714,Terms.Together,Share,true);
        check(a.Arts.Count==1&&b.Arts.Count==4&&b.Arts.Contains(0)&&b.Slots==3&&a.Mind.Practice[(int)Share]==1,"fourth law shared with companion whose active slots are full");
        for(int seed=1;seed<100;seed++){
            (w,a,b)=Expedition(seed,Terms.Together,Hoard);
            if(a.Ties?.Secrets?.Count==1)break;
        }
        check(a.Ties?.Secrets?.Count==1&&a.Temper.Name=="吝啬"&&b.Ties?.Cases==null&&b.Temper.Name=="坦荡"&&
            a.History.Any(e=>e.Type==Deed.Tempered&&e.Other==b.Id&&e.Tick==w.Tick)&&
            !b.History.Any(e=>e.Type is Deed.Grudge or Deed.Tempered||e.Text.Contains("藏")),
            "only the owner changes from generous to stingy while the deception stays hidden");
        b.Links[a.Id].Memories=[new(Grace.Rescue,1,0)];
        w.Attune(a,Meditate,1);w.Attune(b,Talk,1);w.Attune(b,Revenge,2);w.Attune(b,Reconcile,2);
        twin=Round(w);
        long origin=w.Tick;
        w.Advance(4*Month);twin.Advance(4*Month);
        check(Storage.Hash(twin)==Storage.Hash(w)&&b.Ties?.Cases?.Single() is {Cause:Offense.Deceit} cause&&
            cause.Origin==origin&&cause.Known==w.Tick&&Owed(b,a.Id)?.Kind==Grace.Rescue&&b.Temper.Name=="深沉"&&
            b.History.Any(e=>e.Type==Deed.Tempered&&e.Other==a.Id&&e.Tick==cause.Known),
            "recognition in a later conversation changes the witness only on discovery, preserving the rescue debt");
        var hash=Storage.Hash(w);var view=new MindFrame();for(int i=0;i<8;i++)w.Observe(b,view);
        check(Storage.Hash(w)==hash&&view.Block(Revenge)==Inhibit.Muted&&view.Block(Reconcile)==Inhibit.Muted,
            "muted nodes and read-only repeated previews do not act");
        w.Attune(b,Reconcile,1);b.ReconsiderRoad=true;b.Act=Rest;b.Until=w.Tick+1;w.Advance(1);
        check(b.Act==Reconcile&&b.Ties!.Cases![0].State==Response.Forgiven&&Owed(b,a.Id)!=null&&b.Origin==Origin.Heaven&&
            b.NatureIds.Any(id=>Natures[id].Name=="宽厚")&&NatureError(b.NatureIds,false)=="",
            "forgiving serious deception can foster tolerance without erasing a favor or changing birth origin");
        w=Round(w);w.Advance(2000);
        check(w.Get(b.Id)!.History.Count(x=>x.Type==Deed.Exposed)==1,"no repeated exposure on later meetings or reload");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();w.SeedHistoricalArt(a);w.Apprentice(b,a,true);
        b.Ties=new(){Cases=[new(){Target=a.Id,Cause=Offense.Breach,Art=0}]};
        b.Until=1;a.Until=4000;b.ReconsiderRoad=true;w.Attune(b,Revenge,1);
        w.Advance(1);
        check(b.Act==Revenge&&b.Ties.Cases[0].State is Response.Paid or Response.Severed&&
            (b.Arts.Count==1)==(b.Ties.Cases[0].State==Response.Paid),"real confrontation either transfers law once or breaks ties");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();w.Apprentice(b,a,true);w.SeedHistoricalArt(b);
        b.Ties=new(){Cases=[new(){Target=a.Id,Cause=Offense.Breach,Art=0}]};
        w.Observe(b,view);check(!view.Available(Teach),"unresolved betrayal prevents unsolicited tuition");
        a.Act=Heal;a.Until=500;w.Observe(b,view);check(view.Block(Aid)==Inhibit.Distrust,"betrayed teacher may refuse local aid");
        a.Act=Rest;a.Until=2000;
        var friend=w.SpawnAt(0,w.Cell(b.Site)+6);friend.Until=2000;b.Friend=friend.Id;friend.Links[b.Id]=new(){Like=100};
        friend.PreviouslyMet(b);w.PlaceAt(a,w.Locate(0,w.Cell(b.Site)+22));w.Groups();b.Until=1;b.ReconsiderRoad=true;w.Attune(b,Revenge,1);
        w.Advance(1);
        check(b.Ties.ResolveUntil>w.Tick&&w.Letters?.Length==1&&friend.History.All(e=>e.Type!=Deed.Counsel),"seek witness in range, no knowledge ahead of delivery");
        b.ReconsiderRoad=true;twin=Round(w);w.Advance(250);twin.Advance(250);
        check(Storage.Hash(w)==Storage.Hash(twin)&&friend.History.Count(e=>e.Type==Deed.Counsel)==1&&
            friend.Ties?.Cases==null&&b.Act==Meditate&&friend.Heard?[a.Id].CautionUntil>w.Tick&&!friend.KnowsPerson(a.Id),
            "one warning cannot become a new feud, forbearance actually favors cultivation");
        w.Advance(3000);
        check(b.History.Count(e=>e.Type==Deed.Redress)<=2&&friend.History.Count(e=>e.Type==Deed.Counsel)==1,"bounded attempts and no gossip chain");
        var invalid=Round(w);invalid.Get(b.Id)!.Ties!.Cases![0].Known=w.Tick+1;
        try{Round(invalid);throw new Exception("bad date accepted");}catch(InvalidDataException){check(true,"reject grievance learned in the future");}
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand(1);
        var elder=w.SpawnOnLand();w.Apprentice(elder,a,true);
        w.SeedHistoricalArt(b);elder.Ties=new(){Cases=[new(){Target=b.Id,Cause=Offense.Breach,Art=0}]};
        elder.End=500;elder.Until=1;b.Until=2000;a.Until=1000;
        a.Links[elder.Id].Like=100;
        elder.ReconsiderRoad=true;w.Attune(elder,Revenge,2);w.Attune(elder,Reconcile,1);
        w.Advance(1);
        check(a.Ties?.Cases?[0].State==Response.Ended&&elder.Ties.Cases![0].State==Response.Forgiven,
            "teacher releases pupil if the grievance is forgiven after making a request");
        foreach(var grievance in new[]{Offense.Absence,Offense.Breach}){
            w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();
            if(grievance==Offense.Breach)w.SeedHistoricalArt(a);
            a.Links[b.Id]=new(){Like=-25,Trust=-95};
            var dispute=new Dispute{Target=b.Id,Cause=grievance,Art=grievance==Offense.Breach?0:-1};
            a.Ties=new(){Cases=[dispute]};
            a.Until=1;b.Until=2000;a.PreviouslyMet(b);a.ReconsiderRoad=true;w.Attune(a,Revenge,1);w.Attune(a,Reconcile,2);
            w.Advance(1);
            var tie=Round(w).Get(a.Id)!.Links[b.Id];
            check(grievance==Offense.Absence?dispute.State==Response.Ended&&tie is {Like:-25,Trust:-100}:
                dispute.State==Response.Severed&&tie is {Like:-25,Trust:-95},
                grievance+" distancing or breaking ties cannot raise negative affinity");
        }
        Wishes(schema,check);
    }
    static void Wishes(Rules schema,Action<bool,string> check){
        var w=new World(55,0,schema,new(schema.Default){["insight"]=0,["risk"]=0},
            [Region.Generate(55,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);
        var master=w.SpawnOnLand();var target=w.SpawnOnLand();w.SeedHistoricalArt(target);
        master.PreviouslyMet(target);master.Ties=new(){Cases=[new(){Site=master.Site,Target=target.Id,Cause=Offense.Deceit,Art=0,State=Response.Severed}]};
        master.End=35;master.Until=35;target.Until=3000;master.Star=true;
        var students=new List<Actor>();
        for(int i=0;i<5;i++){
            var p=w.SpawnOnLand();w.Apprentice(master,p,true);p.Until=250;
            p.Links[master.Id].Like=i==1?0:100;
            if(i!=2)w.Promote(p,true);
            if(i==1){p.Links[target.Id]=new(){Like=100,Memories=[new(Grace.Rescue,0,0)]};p.PreviouslyMet(target);}
            p.ReconsiderRoad=true;
            if(i is 3 or 4)w.PlaceAt(p,w.Locate(0,w.Cell(master.Site)+(i==3?6:54)));
            students.Add(p);
        }
        foreach(var present in students.Take(3).Append(master).Append(target))w.PlaceAt(present,master.Site);
        w.Groups();w.Promote(target,true);
        // The three nearby pupils hear the same last words before the crowd disperses.
        w.LeaveWord(master);
        w.Advance(1);
        check(students[0].Ties?.Cases?[0].State==Response.Pledged&&students[1].Ties?.Cases?[0].State==Response.Declined&&
            students[2].Ties?.Cases?[0].State==Response.Deferred,"one request, three independent responses including the rescuer exception");
        check(master.History.Count(x=>x.Type==Deed.Testament)==4&&w.Letters?.Length==1&&students[3].Ties==null&&students[4].Ties==null,"only reachable distant pupil receives sealed letter");
        w.Advance(35);var copy=Storage.Decode(Storage.Encode(w),schema);
        w.Advance(150);copy.Advance(150);
        check(w.Get(master.Id)==null&&master.History.Count==0&&w.Books[0].Id==master.Id&&
            students[3].Ties?.Cases?[0].Master==master.Id&&students[4].Ties==null&&Storage.Hash(w)==Storage.Hash(copy),
            "letter outlives teacher, round-trip delivers once and out-of-range pupil never inherits");
        w.Advance(65);
        check(students[0].Act==Revenge&&students[1].History.All(e=>e.Type!=Deed.Redress)&&
            students[1].Links[target.Id].Trust==0&&Owed(students[1],target.Id)!=null,"autonomous posthumous pursuit and preserved rescue debt");
        var walker=students[3];
        check(walker.Act==Revenge&&walker.Moving&&walker.Focus==master.Site,"pursuit travels to the known scene of the offense");
        var midway=Storage.Decode(Storage.Encode(w),schema);
        w.Advance(1000);midway.Advance(1000);
        check(Storage.Hash(w)==Storage.Hash(midway)&&target.History.Count(e=>e.Type==Deed.Restitution)<=1,
            "pursuit survives save en route, no duplicate restitution for one school");
        var witness=copy.Get(students[0].Id)!;var lost=copy.Get(target.Id)!;
        copy.PlaceAt(witness,lost.Site);copy.PlaceAt(lost,lost.Site);copy.Groups();
        check(copy.SawPassing(witness,lost),"pupil can witness the target's death before ending the wish");
        copy.Die(lost,"寿尽");copy.Advance(600);
        check(witness.KnowsDeath(lost.Id)&&witness.Ties!.Cases![0].State==Response.Ended,"deceased target closes outstanding wish");
    }
}
}
