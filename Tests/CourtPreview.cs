using WenXian.Sim;
using static WenXian.Sim.World;

// A directed, playable opening. It is never used by world generation or balance surveys.
internal static class CourtPreview {
    public static void Build(Rules rules,string file,int seed=1612){
        const int n=128,mid=n*65+62,eastern=mid+13;
        byte[] land=Region.Generate(seed,0,n,n).Cells;
        var random=new Random(seed);
        for(int i=0;i<land.Length;i++){
            int x=i%n-mid%n,y=i/n-mid/n;
            if(x*x+y*y>34*34)continue;
            if((Math.Abs(x)<15&&Math.Abs(y)<5)||Math.Abs(x)<4&&y>=-25&&y<24||
                (Math.Abs(x)<=21&&Math.Abs(y)<11)||Math.Abs(x)<10&&Math.Abs(y)<29)
                land[i]=(byte)(random.Next(100)<19?2:1);
        }
        var m=Region.Generate(seed,0,n,n,pixels:land);
        var w=new World(seed,0,rules,maps:[m]);
        void Must(bool pass){if(!pass)throw new Exception("宗门试玩场景条件未满足");}
        Actor Person(int cell,string name="",int rank=1,int path=1,int goal=0){
            var p=w.SpawnAt(0,cell,new BirthPlan{Name=name,Goal=goal,Roots=1});
            w.PlanPath(p,(Discipline)path);
            for(int j=0;j<rank;j++)w.Promote(p,true);
            p.Stones=rank>1?1800:160;p.Until=Month*5;
            w.RefreshOffers(p);return p;
        }
        Sect Found(int k,string chief,string pupil,int[]? posts=null,bool seniorHeir=false){
            var p=Person(k,chief,2,3,3);Must(w.FoundSect(p));
            var s=w.Leads(p)!;p.Stones+=360;Must(w.MoveMaterial(s,p,5,true,360));
            if(pupil=="")return s;
            // The three northern plots are inside the main hall. Start on the paths around it.
            posts??=[1+n,2,2*n];
            for(int j=0;j<(k==eastern?9:8);j++){
                int offset=j switch{0=>posts[0],1=>posts[1],3=>posts[2],8=>3*n,_=>j%3-1+(j/3-1)*n};
                var q=Person(k+offset,j==0?pupil:"",seniorHeir&&j==0?2:j<6?1:0,j%3+1);
                q.Friend=p.Id;Must(w.Admit(s,q));
                q.Belonging=100; // The preview starts with committed defenders on both sides.
                if(j==0)Must(w.Designate(s,q.Id));
            }
            return s;
        }
        // Keep the defenders and reinforcements within marching distance at
        // the new ground pace without speeding up the preview's world clock.
        var west=Found(mid-2,"沈照川","柳怀玉",[2*n-1,2,-3*n],seniorHeir:true);
        // Leave space outside the western ten-cell claim for the eastern hall and dorm.
        var east=Found(eastern,"陆玄微","林初雪",[3,2-n,2+n]);
        // Leave a clear approach to the southern court's first building site.
        var south=Found(mid+n*20,"温景明","江晚舟",[1+n,4,2*n]);
        var prior=Found(mid-n*22,"许长庚","");
        Must(w.Pact(south,prior,true));w.Die(w.Get(prior.Leader)!,"旧伤难愈");
        Must(w.Pact(south,west,true));
        w.Star(w.Get(south.Leader)!);w.Die(w.Get(south.Leader)!,"旧伤难愈");
        if(SecretRealmsEnabled)Must(w.OpenRealmAt(w.Locate(0,mid-n*10),1,true));
        foreach(string name in new[]{"楚闻溪","林西亭","程有竹"}){
            var p=Person(mid-n*10,name);
            if(SecretRealmsEnabled)Must(w.SeekRealm(p));
        }
        // Give the three reserves time to reach the contested ground at the new separation.
        w.Config["warRelief"]=3;w.Config["warDuration"]=7;
        Must(w.DeclareWar(west,east,"边界重叠"));
        var clash=w.Campaigns.Single();
        Must(w.DirectSiege(clash,AssaultPlan.Rush,GuardPlan.Hold));
        w.Advance(1);
        Must(clash.SideA.Count==6&&clash.SideB.Count==6&&(w.Realm!=null)==SecretRealmsEnabled);
        // Only the opening loadout is authored. The simulation decides all hits.
        void Weapon(Actor p,int style){
            foreach(int id in p.Arts.Take(p.Slots))w.SetActive(p,id,false);
            foreach(var item in p.Bag.Gear)if(item.Info.Slot==GearSlot.Attack)item.Equipped=false;
            p.Bag.Papers.RemoveAll(x=>x.Kind is Design.Fire or Design.Thunder or Design.Blast);
            Must(w.AcquireWear(p,Armory.All.First(x=>x.Rank==p.Rank&&x.Slot==BodySlot.Weapon&&x.Focus==Affinity.Attack&&x.Style==style),true));
            w.RefreshOffers(p);
        }
        void Prepare(List<int> side){
            var line=side.Select(id=>w.Get(id)!).ToArray();
            var mages=line.Where(p=>p.Path==Discipline.Spell&&p.Rank==1).ToArray();
            Console.WriteLine(string.Join(", ",line.Select(p=>$"{p.Id} {p.Path}")));
            Must(mages.Length>=1);
            var bodies=line.Where(p=>p.Path==Discipline.Body).ToArray();
            Must(bodies.Length>=2);
            Weapon(bodies[0],2);Weapon(bodies[1],8);
            Must(w.AcquireWear(line.First(p=>p.Path==Discipline.Spirit),Armory.Weapon(1,Armory.Staff),true));
            Must(w.SeedHistoricalArt(mages[0])&&w.PreviewSchool(mages[0])?.Name=="焚天火雨");
        }
        string[] chances=["earthArt","heavenArt","blackArt"];
        var save=chances.Select(w.C).ToArray();
        foreach(var key in chances)w.Config[key]=key=="earthArt"?100:0;
        Prepare(clash.SideA);Prepare(clash.SideB);
        for(int i=0;i<chances.Length;i++)w.Config[chances[i]]=save[i];
        // One senior member is on watch while both leaders are on the road.
        var elder=east.Roster.Select(id=>w.Get(id)!).First(p=>!clash.SideB.Contains(p.Id)&&p.Rank>=1);
        east.Elders.Add(elder.Id);

        // The preview starts on the road. All routes, arrivals and impacts
        // are resolved by the same simulation as a spontaneous border war.
        w.Advance(21);
        Must(clash.Clash==0&&clash.SideA.All(id=>w.Get(id)!.Moving));
        byte[] bytes=Storage.Encode(w);var other=Storage.Decode(bytes,rules);Must(Storage.Hash(w)==Storage.Hash(other));
        Console.WriteLine($"COURT PREVIEW seed {seed}, tick {w.Tick}, present {clash.PresentA}:{clash.PresentB}, realms {w.RealmNumber}");
        bool covered=false;w.DuelResolved+=d=>covered|=d.Result.Contains("掩护");
        int peak=0,first=0;
        int seen=0;
        while(w.Campaigns.Count>0&&w.Tick<Year){
            w.Advance(1);
            int count=w.ActiveDuels.Count(d=>d.Unit is {Out:false}&&d.Live!=null);
            if(count>0&&first==0)first=count;
            peak=Math.Max(peak,count);
            if(count!=seen||w.Tick%20==0)Console.WriteLine($"tick={w.Tick} live={count} front={clash.Front} goal={clash.Site} hold={clash.Hold} walking={w.People.Count(p=>p.Moving&&clash.Contains(p.Id))}");
            seen=count;
            foreach(var h in w.ActiveDuels.SelectMany(d=>d.Rounds).Where(h=>!h.SecondLeads&&h.Tick==w.Tick&&(h.Targets>1||h.Intercepted)))
                Console.WriteLine($"hit {w.Tick} {h.Attack.Move} {h.Source} -> {h.Target} x{h.Targets} blocked={h.Intercepted}");
        }
        Console.WriteLine($"alarm={clash.AlarmB.Received} relief={clash.AlarmB.Relief.Count} reenter={clash.Reentries} deaths={clash.Deaths} escapes={w.Escapes} cover={covered} loot={clash.LootGoods}");
        Console.WriteLine($"first={first} peak={peak} contact={clash.Clash} engagements={clash.Bouts}");
        foreach(var e in w.Chronicle(campaign:clash.Id).Reverse())Console.WriteLine($"{e.Tick} {e.Text}");
        other.Advance(w.Tick-other.Tick);
        Must(peak>=12&&first<peak&&Storage.Hash(other)==Storage.Hash(w));
        Must(clash.AlarmB.Received>clash.AlarmB.Sent&&clash.AlarmB.Recipient==elder.Id&&
            clash.AlarmB.Relief.Count==3&&clash.Reentries>0&&clash.Deaths>0&&w.Escapes>0&&
            clash.Hold>=w.I("warHold")&&covered&&w.Chronicle(campaign:clash.Id).Count()==2);
        Must(clash.LootGoods>0&&west.Ledger.Count(e=>e.Text.StartsWith("掠库"))==1&&
            east.Ledger.Count(e=>e.Text.Contains("掠库"))==1);
        w.Advance(Year);other.Advance(Year);
        Must(Storage.Hash(w)==Storage.Hash(other)&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),rules)));
        File.WriteAllBytes(file,bytes);Console.WriteLine("PASS playable preview and one year continuation");
    }
}
