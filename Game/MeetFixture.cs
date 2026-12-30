namespace WenXian.Sim;

// Dedicated capture scenes and standalone simulation tests only.
internal static class MeetFixture {
    internal const int Size=128,Mid=64*Size+64;
    internal static World Create(Rules rules,int count=5,int foundation=4,int maps=1,int seed=3721,bool liveDodge=false){
        int size=count<=8?Size:384;
        var terrain=Enumerable.Range(0,maps).Select(i=>Region.Generate(seed+i,i,size,size,
            pixels:Enumerable.Repeat((byte)1,size*size).ToArray())).ToArray();
        var w=new World(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["stipend"]=0,["insight"]=0,["evadeWill"]=liveDodge?rules.Default["evadeWill"]:0,["plunder"]=0,["sectGiftChance"]=0
        },terrain);
        if(count>8&&w.PlaceMeetSite(0,size/2*(size+1)) is {Length:>0} error)throw new Exception(error);
        for(int i=0;i<count;i++)Found(w,0,i,i<foundation);
        return w;
    }
    internal static void Found(World w,int map,int i,bool foundation){
        int[] cells=[Mid-33,Mid+33,Mid+33*Size,Mid-33*Size,Mid+32*Size+33,
            Mid+33*Size-33,Mid-33*Size-33,Mid-33*Size+33];
        Actor Born(int at,bool higher){
            var p=w.SpawnAt(map,at,new BirthPlan{Type=6,Roots=1,Goal=0});
            if(higher){w.PlanPath(p,Discipline.Body);w.Promote(p,true);}
            w.SetConsignment(p,false);p.Until=World.Year*30;
            return p;
        }
        int size=w.Maps[map].Width;
        int cell=size==Size?cells[i]:size/2*(size+1)+(i%5-2)*68+(i/5*68-102)*size;
        var leader=Born(cell,true);leader.Stones=5000;
        if(!w.FoundSect(leader))throw new Exception("大会场景建宗失败 "+i);
        var s=w.Leads(leader)!;
        void Send(bool high){
            var student=Born(cell+1,high);
            if(!w.Admit(s,student))throw new Exception("大会场景收徒失败 "+w.AdmissionBlock(s,student));
        }
        Send(false);if(foundation)Send(true);
    }
}
