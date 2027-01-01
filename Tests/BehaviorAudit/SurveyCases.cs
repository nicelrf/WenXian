namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void SurveyCases(){
            RunCase("P13","听过一座次品矿后，还会向知情好友打听吗",()=>{
                const int n=256,k=128*n+24;
                (bool sent,bool started) Request(int seed,bool hasLow,bool directly){
                    var w=Field(seed,maps:[Grass(seed,0,n,(k+113,0),(k+117,3))]);
                    var a=Person(w,k,2);var contact=Person(w,k,2);
                    a.Stones=0;Meet(w,a,contact,95,95);
                    w.Advance(1);
                    var low=w.Mines.Values.Single(m=>m.Grade==0);
                    var high=w.Mines.Values.Single(m=>m.Grade==3);
                    Know(w,a,hasLow?[low]:[]);Know(w,contact,high);
                    Require(w.CanMessage(a,contact.Site)&&w.CanMessage(contact,a.Site)&&w.SameLand(a.Site,high.Mouth)&&
                        w.Distance(a.Site,high.Mouth)>w.Sense(a)&&!a.Prospects.ContainsKey(high.Site)&&
                        !w.FieldMail.Any(f=>f.To==a.Id&&f.Mine!=null),"消息或传讯范围对照未成立");
                    if(directly)w.AskMiner(a);else w.SeekOre(a);
                    var letter=w.FieldMail.FirstOrDefault(f=>f.To==a.Id&&f.Mine?.Site==high.Site&&f.From==contact.Id);
                    bool started=a.LastSurvey==w.Tick;
                    long? due=letter?.Due;
                    if(letter!=null)w.Advance(letter.Due-w.Tick);
                    bool received=a.Prospects.ContainsKey(high.Site);
                    Record(new{seed,hasLow,directly,started,due,received,a.LastSurvey,roll=IdentityRoll(seed,a.Id,81721)%100});
                    return(received,started);
                }
                int chosen=0;
                foreach(int seed in Enumerable.Range(418,512).Where(s=>IdentityRoll(s,1,81721)%100<7).Take(8)){
                    var test=Request(seed,false,false);
                    if(test.sent&&test.started){chosen=seed;break;}
                }
                Require(chosen>0,"没有找到知情好友成功回信并送达的对照");
                var low=Request(chosen,true,false);var direct=Request(chosen,true,true);
                Require(low.started&&direct.sent,"已知次品时未通过相同探矿门槛或好友不能回信");
                Inspect(!low.sent,"结丹缺钱，好友愿意告知同陆极品矿。两次都通过探矿门槛，已知次品时不再主动问人，单独调用问矿仍能收到消息。",
                    "已知低品矿时仍会向同一好友取得更好矿讯。");
            });
            RunCase("P14","境界提升能不能发现更远的矿",()=>{
                const int n=128,at=64*n+16;
                bool Discover(int rank){
                    var w=Field(maps:[Grass(714,0,n,(at+5,0),(at+64,3))]);
                    var a=Person(w,at,rank);Know(w,a);
                    w.ObserveField(a,privateOnly:true);
                    var grades=a.Prospects.Values.Select(t=>t.Grade).Order().ToArray();
                    Record(new{w.Seed,a.Id,a.Rank,range=w.Sense(a),grades});
                    Require(grades.Contains(0),"近矿没有被看见");
                    return grades.Contains(3);
                }
                bool weak=Discover(0),strong=Discover(2);
                Inspect(weak||!strong,"远处极品矿没有按境界拉开发现范围。","五格次品都可发现。六十四格外的极品，结丹的神识可以发现，炼气看不到。");
            });
        }
    }
}
