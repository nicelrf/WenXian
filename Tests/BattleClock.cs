using WenXian.Sim;

// A single simulation tick can release either fighter, launch another spell,
// or begin pursuit. Follow the original pair through those transitions.
static class BattleClock {
    public static Duel Current(World w,Duel start){
        bool Same(Duel d)=>d.First==start.First&&d.Second==start.Second&&d.Started==start.Started;
        if(w.Get(start.First)?.Encounter is {} active&&Same(active))return active;
        return w.Duels.LastOrDefault(Same)??throw new Exception($"lost battle {start.First}/{start.Second} started {start.Started} at tick {w.Tick}");
    }
    public static Duel Until(World w,Duel start,Func<Duel,bool> reached,string label){
        Duel? resolved=null;
        void Observe(Duel d){
            if(d.First==start.First&&d.Second==start.Second&&d.Started==start.Started)resolved=d;
        }
        w.DuelResolved+=Observe;
        try{
            var d=Current(w,start);
            while(!reached(d)){
                if(!d.Ongoing||w.Tick-start.Started>=World.Year*2)
                    throw new Exception($"battle {d.First}/{d.Second} failed to reach {label}, tick {w.Tick}, {d.Rounds.Count} strikes, {d.Result}");
                w.Advance(1);d=resolved??Current(w,start);
            }
            return d;
        }finally{w.DuelResolved-=Observe;}
    }
    public static Duel Finish(World w,Duel d)=>Until(w,d,b=>!b.Ongoing,"settlement");
    public static Duel Pursuit(World w,Duel d)=>Until(w,d,b=>b.Ongoing&&b.Chase!=null,"pursuit");
}
