namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckOreKnowledge(Rules rules,Action<bool,string> check){
        // Select a coast and survey destinations on a fresh procedural map.
        const int seed=207,side=96;
        var w=new World(seed,0,rules,new(rules.Default){
            ["mineDensity"]=1000000,["visitors"]=0,["risk"]=0,["sectChance"]=0
        },[Region.Generate(seed,0,side,side)]);
        var m=w.Maps[0];
        var land=Enumerable.Range(0,m.Cells.Length).Where(m.OpenGround).ToArray();
        int home=land.First(k=>m.LandSize(k)>400&&land.Any(b=>m.DistanceSquared(k,b)<20*20&&!m.Connected(k,b)));
        int other=land.First(k=>!m.Connected(k,home)&&m.DistanceSquared(k,home)<20*20);
        int[] patches=land.Where(k=>m.Connected(k,home)&&m.DistanceSquared(k,home)<19*19)
            .DistinctBy(k=>(k%side/8,k/side/8)).Take(6).ToArray();
        Actor Person(bool female=false){
            var a=w.SpawnAt(0,home,new(){Woman=female});
            a.Until=40*Year;
            return a;
        }
        void Survey(Actor p,int i){
            w.Advance(1);
            w.PlaceAt(p,w.Locate(0,patches[i]));
            p.Errand=FieldErrand.Prospect;w.FinishErrand(p);
            w.PlaceAt(p,w.Locate(0,home));p.Until=40*Year;
        }
        var a=Person();var b=Person(true);var c=Person();var visitor=Person();
        check(w.Mines.Count==0&&patches.Length==6&&w.LocalOreDoubt(a)==0,"无矿地图不预先知道贫矿");
        Survey(a,0);Survey(a,0);
        check(w.LocalOreDoubt(a)==0,"原地复勘不冒充多个地点");
        Survey(a,1);
        check(w.LocalOreDoubt(a)==40&&w.LocalOreDoubt(visitor)==0,"亲勘多地开始存疑，未交流的同地人不知情");
        w.TeachSurveys(a,b,"听");w.TeachSurveys(b,c,"听");w.TeachSurveys(c,a,"听");
        check(w.LocalOreDoubt(c)==40&&a.Surveys!.Count==3&&c.Surveys!.All(n=>n.Source==a.Id),"多人转述、循环回传均保留单一源头");
        Survey(b,2);Survey(b,3);w.TeachSurveys(b,a,"听");
        check(w.LocalOreDoubt(a)==80&&w.BelievesOreScarce(a),"两个来源、四处实勘足以转向其他生计");
        Survey(c,4);Survey(c,5);w.TeachSurveys(c,a,"听");
        check(w.LocalOreDoubt(a)==98&&a.History.Any(e=>e.Text.Contains("多位探矿人")),"三位勘探者六地互证，并写入生平");
        w.PlaceAt(a,w.Locate(0,other));
        check(w.LocalOreDoubt(a)==0,"隔水的新地带不能套用对岸判断");
        w.PlaceAt(a,w.Locate(0,home));
        int skipped=0;
        long time=w.Tick;
        for(int i=0;i<50;i++){w.Tick=time+i*Year;if(w.SkipOreSurvey(a))skipped++;}
        w.Tick=time+SurveyAge;
        check(w.LocalOreDoubt(a)==0,"长期无人复勘则旧闻失效");
        w.Tick=time;
        check(skipped>40&&skipped<50,"高度确信后存在很低的复勘机会");
        for(int i=0;i<50&&!w.SkipOreSurvey(a);i++)w.Tick+=Year;
        a.RidgeSearch=new RidgeSurvey{Map=0,Revision=m.Revision,Ridge=0,Last=home,Started=w.Tick};
        check(w.SkipOreSurvey(a)&&!w.SeekOre(a)&&a.RidgeSearch.Ridge<0&&!a.Moving,
            "已开始的沿山巡查也会在本地有贫矿共识时停查");
        a.RidgeSearch=null;w.Tick=time;
        var apprentice=Person();
        check(w.Apprentice(a,apprentice,true)&&w.LocalOreDoubt(apprentice)==98,"当面拜师传承矿情");
        a.PreviouslyMet(b);w.EditTie(a,b,DivineTie.Pair);w.Advance(1);
        var child=w.NewChild(a,b);
        check(w.LocalOreDoubt(child)==98&&child.Surveys!.All(n=>n.Source!=child.Id),"父母传给子女地方见闻，不增加证人");
        var letter=w.FieldReport(a,visitor,false);
        check(letter.Survey!=null&&visitor.Surveys==null,"收信前不能提前取得见闻");
        w.FieldMail.Add(letter);
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(copy)==Storage.Hash(w),"勘察存档和在途来信原样读回");
        long duration=letter.Due-w.Tick+Year;
        copy.Advance(duration);w.Advance(duration);
        check(visitor.Surveys?.Contains(letter.Survey!.Value)==true&&Storage.Hash(copy)==Storage.Hash(w),"来信按期传递，读档续推一年相同");
        var leader=copy.SpawnAt(0,home);
        copy.TeachSurveys(copy.Get(a.Id)!,leader,"听");
        copy.PlanPath(leader,Discipline.Body);copy.Promote(leader,true);leader.Stones=1000;
        foreach(int site in land.Where(k=>m.Connected(k,home)&&m.DistanceSquared(k,home)<20*20)){
            copy.PlaceAt(leader,copy.Locate(0,site));
            if(copy.FoundSect(leader))break;
        }
        check(copy.Leads(leader)?.SurveyBook?.Count>0,"开宗时将本地实勘记入宗门典册");
        var court=copy.Leads(leader)!;
        var pupil=copy.Spawn(court.Site);
        check(copy.Admit(court,pupil)&&copy.BelievesOreScarce(pupil),"新人入宗后在山门查阅矿情");
        check(Storage.Hash(copy)==Storage.Hash(Storage.Decode(Storage.Encode(copy),rules)),"宗门典册存读一致");
        leader.Surveys!.Add(leader.Surveys[0]);
        bool rejected=false;
        try{Storage.Decode(Storage.Encode(copy),rules);}catch(InvalidDataException){rejected=true;}
        check(rejected,"卷宗不接受勘矿证据重复记账");
        int tiny=land.First(k=>m.LandSize(k)<=7&&w.RestingGround(null,0,k));
        var lone=w.SpawnAt(0,tiny);
        check(w.SurveyIslet(lone)&&w.LocalOreDoubt(lone)==0,"小岛尽收神识时可以就地勘察，初次不妄下结论");
        lone.Until=w.Tick+4*Year;w.Advance(3*Year);
        check(w.SurveyIslet(lone)&&w.BelievesOreScarce(lone),"孤身在小岛多次实勘也能意识到缺矿");
        var edited=(byte[])m.Cells.Clone();
        edited[patches[0]]=m.Cells[patches[0]]==(byte)Ground.Wood?(byte)Ground.Grass:(byte)Ground.Wood;
        w.Reshape(0,edited);w.ReadField(letter);
        check(w.LocalOreDoubt(a)==0&&w.LocalOreDoubt(child)==0,"地形改变后不沿用旧判断，旧信不能恢复");
        var rich=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
        var mine=rich.Mines.Values.First();int at=rich.Cell(mine.Mouth);
        var nearby=rich.Maps[0];var speaker=rich.SpawnAt(0,at);
        int[] cells=Enumerable.Range(0,nearby.Cells.Length)
            .Where(k=>nearby.Connected(at,k)&&nearby.DistanceSquared(at,k)<19*19&&
                rich.Mines.Values.All(v=>nearby.DistanceSquared(k,rich.Cell(v.Site))>10*10))
            .DistinctBy(k=>(k%128/8,k/128/8)).Take(6).ToArray();
        var solo=rich.SpawnAt(0,cells[0]);solo.Until=40*Year;
        foreach(int k in cells){
            rich.Advance(1);rich.PlaceAt(solo,rich.Locate(0,k));
            rich.ObserveField(solo);rich.CompleteOreSurvey(solo);
        }
        check(solo.Prospects.Count==0&&rich.LocalOreDoubt(solo)==80,"独行者分散实勘可判断贫矿，未观察到实矿时允许误判");
        rich.ReadField(new(solo.Id,rich.Tick,Mine:speaker.Prospects[mine.Site],From:speaker.Id));
        check(rich.LocalOreDoubt(solo)==0,"确切矿口消息纠正附近贫矿判断");
        var changed=(byte[])nearby.Cells.Clone();changed[rich.Cell(mine.Site)]=(byte)Ground.Grass;
        rich.Reshape(0,changed);rich.ObserveField(solo);
        check(solo.Prospects.ContainsKey(mine.Site),"矿峰消失时，神识之外的人不会凭空得知");
        rich.PlaceAt(solo,rich.Locate(0,at));rich.ObserveField(solo);
        check(!solo.Prospects.ContainsKey(mine.Site),"亲临勘察后纠正已消失的旧矿讯");
    }

    internal static void ObserveOreKnowledge(Rules rules,int seed,int population,int years){
        var w=new World(seed,population,rules,maps:[Region.Generate(seed,0,96,96)],greatWild:true);
        var land=w.Maps[0];
        Console.WriteLine($"seed={seed} 96×96 people={population} mines={w.Mines.Count} years={years}");
        int sum=0,search=0,craft=0,study=0,medium=0,high=0,hearsay=0,known=0;
        for(int month=1;month<=years*12;month++){
            w.Advance(Month);
            foreach(var p in w.People){
                if(p.Child||w.OnMap(p)!=0||!land.Land(w.ActualCell(p))||
                   w.Mines.Values.Any(n=>n.Mouth>=0&&land.Connected(w.ActualCell(p),w.Cell(n.Mouth))))continue;
                sum++;
                if(p.Errand==FieldErrand.Prospect)search++;
                if(p.ProduceTrip!=null||p.ProduceWork!=null)craft++;
                if(p.Act==Work.Meditate)study++;
                int doubt=w.LocalOreDoubt(p);
                if(doubt>=40)known++;
                if(doubt>=80)medium++;
                if(doubt>=98)high++;
                if(p.Surveys?.Any(n=>n.Source!=p.Id)==true)hearsay++;
            }
            if(month!=12&&month%120!=0&&month!=years*12)continue;
            string P(int n)=>(100d*n/Math.Max(1,sum)).ToString("F2");
            Console.WriteLine($"year={month/12} dryAdultMonths={sum} search%={P(search)} gather%={P(craft)} study%={P(study)} doubt40+%={P(known)} doubt80+%={P(medium)} doubt98%={P(high)} heard%={P(hearsay)} caves={w.Caves.Count}");
            sum=search=craft=study=medium=high=hearsay=known=0;
        }
    }
}
