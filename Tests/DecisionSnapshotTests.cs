using System.Text.Json;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckDecisionSnapshots(Rules rules,Action<bool,string> check){
        var w=new World(418,0,rules,maps:[Region.Generate(418,0,96,96)]);
        var cell=w.Maps[0].FindLand(27);
        var a=w.SpawnAt(0,cell);
        var b=w.SpawnAt(0,cell);
        w.Groups();
        a.Links[b.Id]=new Bond{Like=80,Trust=80};
        b.Links[a.Id]=new Bond{Like=80,Trust=80};
        // Alternate owners and include both unrolled and rolled previews.
        // An abandoned preview must never overwrite an earlier record.
        string Frame(MindFrame f)=>JsonSerializer.Serialize(f,Rules.Json);
        for(int i=0;i<14;i++){
            var p=i%2==0?a:b;
            var other=p==a?b:a;
            var previous=p.Mind.Recent.Take(2).Select(Frame).ToArray();
            w.Observe(p,w.response,null,other);
            if(i%3!=0)w.Choose(w.response);
            int draw=w.response.Draw;
            var old=p.Mind.Recent.Count<3?null:p.Mind.Recent[2];
            var expected=new MindFrame();
            w.Observe(p,expected,null,other);
            expected.Rolled=w.response.Rolled;
            expected.Draw=expected.Rolled?draw:old?.Draw??-1;
            ulong rng=w.State;
            var actual=p.Mind.Accept(ref w.response);
            if(Frame(actual)!=Frame(expected)||actual.Draw!=expected.Draw||actual.Companion!=expected.Companion||
               actual.Friend!=expected.Friend||actual.Case!=expected.Case||actual.Relic!=expected.Relic||
               actual.Teacher!=expected.Teacher||actual.Student!=expected.Student||actual.Disciple!=expected.Disciple||
               actual.MayDecline!=expected.MayDecline||actual.Ruin!=expected.Ruin||w.State!=rng||
               !p.Mind.Recent.Skip(1).Select(Frame).SequenceEqual(previous))throw new Exception("response differs "+i);
            string hash=Storage.Hash(w);
            w.Observe(other,w.response);
            if(Storage.Hash(w)!=hash||w.response.Draw!=draw)throw new Exception("scratch frame aliases history");
        }
        check(true,"accepted and abandoned replies preserve prior draws, RNG and three independent records");
        // The existence query must retain the isolated-land fallback and
        // the normal ordered, complete candidate list.
        var land=new byte[96*96];land[2100]=(byte)Ground.Grass;
        foreach(var map in new[]{w.Maps[0],Region.Generate(419,0,96,96,pixels:land)}){
            var scene=new World(419,0,rules,maps:[map]);
            var origin=map.FindLand(2100);
            var host=scene.SpawnAt(0,origin);
            var guests=Enumerable.Range(0,16).Select(i=>scene.SpawnAt(0,origin)).ToArray();
            foreach(var g in guests){scene.Converse(host,g);host.Links[g.Id].Like=host.Links[g.Id].Trust=80;}
            var ids=new int[16];
            for(int i=0;i<=16;i++){
                if(i!=0){
                    var busy=guests[i-1];busy.Act=Heal;
                    // A sender cannot see a recipient's current work. The reply can decline.
                    if(!scene.CanSendOuting(host,busy)||scene.CanAsk(host,busy))throw new Exception("busy guest invitation");
                    host.Links.Remove(busy.Id);
                }
                int count=scene.OutingContacts(host,ids);
                if(!ids.Take(count).SequenceEqual(guests.Skip(i).Select(g=>g.Id)))throw new Exception("guest order changed");
                bool possible=count>0&&(NearbyWalk(scene.Maps[0],origin,Math.Min(8,scene.I("radius")))>=0||
                    ids.Take(count).Select(id=>scene.Get(id)!).Any(g=>scene.CanOfferGift(host,g)||scene.CanOfferSect(host,g)));
                if(scene.CouldInvite(host)!=possible)throw new Exception("invitation preview differs "+i);
            }
        }
        check(true,"invitation preview agrees with full search including isolated land, busy and last guests");
        // A new mutual friend must remain discoverable after the history index
        // has already been populated. Old reactions cannot be applied twice.
        var d=new Dispute{Target=b.Id,Cause=Offense.Assault,Site=a.Site};
        for(int i=0;i<13;i++){
            var f=w.SpawnAt(0,cell);
            foreach(var owner in new[]{a,b}){
                w.Converse(owner,f);owner.Links[f.Id].Like=f.Links[owner.Id].Like=100;
            }
            w.HearFriendship(a,b,d,f);
            w.HearFriendship(a,b,d,f);
            if(d.Reactions?.Count!=i+1||d.Reactions[i].Friend!=f.Id)throw new Exception("friend discovery order "+i);
            if(i==10)d=JsonSerializer.Deserialize<Dispute>(JsonSerializer.Serialize(d,Rules.Json),Rules.Json)!;
        }
        check(true,"mutual friends enter a feud once each before and after reaction history reload");
    }
}
