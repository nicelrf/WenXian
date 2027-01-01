using static WenXian.Sim.Work;

namespace WenXian.Sim;
public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        World RaidWorld(int seed){
            const int mid=32*64+32;
            var w=new World(seed,0,rules,new(rules.Default){
                ["plunder"]=100,["ransom"]=17,["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,
                ["risk"]=0,["disciples"]=0,["sectChance"]=0
            },[Grass(seed,0,64)]);
            var leader=w.SpawnAt(0,mid,new BirthPlan{NatureIds=[HeartId("贪婪")]});
            foreach(int offset in new[]{-1,-64,-2}){
                var p=w.SpawnAt(0,mid+offset,new BirthPlan{NatureIds=[HeartId("残暴")]});
                Meet(w,leader,p,72,0);w.Attune(p,Keep,1);
            }
            var target=w.SpawnAt(0,mid+3,new BirthPlan{NatureIds=[HeartId("质朴")]});
            foreach(var p in w.People){
                p.Until=Year*3;p.Stones=100;p.Bag.AddPaper(Design.Fire,0,2,16);w.RefreshOffers(p);
            }
            target.Xp=w.Need(target)*.21;
            w.AcquireWear(target,Armory.Get(0,BodySlot.Robe,Affinity.Myth),true);
            w.Advance(1);w.Groups();
            return w;
        }
        void RelationshipCases(){
            RunCase("14","初识、故交和陌生人的远近会合",()=>{
                const int site=64*128+16;
                (bool accepted,long travel) Reply(int seed,int distance,int bond){
                    var w=Field(seed);var a=Person(w,site,1);var b=Person(w,site);
                    if(bond>=0)Meet(w,a,b,bond,bond);
                    w.PlaceAt(b,w.Locate(0,site+distance));w.Groups();
                    var o=new Outing{Kind=OutingKind.Ramble,Leader=a.Id,Origin=a.Site,Destination=a.Site,
                        Stage=OutingStage.Letters,Members=[a.Id],Asked=[b.Id]};
                    bool ask=w.CanAsk(a,b);bool accepted=w.AnswerOuting(a,b,o);
                    long travel=w.EstimateArrival(b,a.Site,b.End)-w.Tick;
                    Record(new{seed,bond,distance,ask,accepted,travel,remaining=b.End-w.Tick,priorTalk=b.KnowsPerson(a.Id),b.Type,
                        draw=b.Mind.Recent.FirstOrDefault()?.Draw,like=b.Affinity(a.Id)});
                    return(accepted,travel);
                }
                const int first=418;
                Require(!Reply(first,85,-1).accepted,"未相识也能接受普通邀约");
                for(int seed=first;seed<first+24;seed++){
                    var far=Reply(seed,85,1);
                    if(!far.accepted)continue;
                    var near=Reply(seed,2,1);
                    Reply(seed,85,80);
                    Require(far.travel>Year&&near.travel>0,"没有形成长途会合对照");
                    Inspect(near.accepted,"双方仅有交谈记录、双向好感及信任均为 1，近处和单程 "+far.travel+" 刻的游山会合都选择接受。陌生人对照被拦截。",
                        "近远选择存在差异。");
                    return;
                }
                throw new Gap("未观察到初识者同意会合");
            });
            RunCase("15","合谋夺宝的受邀、成队、开战与文娱",()=>{
                var w=RaidWorld(796);w.Config["concede"]=100;
                var log=w.watching=new BehaviorLog();
                var leader=w.People[0];var target=w.People[4];
                Require(w.SeekPlunder(leader)&&leader.Party is {Kind:OutingKind.Raid,Asked.Count:>0},"没有针对活人的夺宝邀约");
                var party=leader.Party;
                var invited=party.Asked.ToArray();
                bool free=invited.All(id=>w.Get(id)!.Party==null);
                Require(free&&party.Members.SequenceEqual([leader.Id]),"未回复就加入队伍");
                Snapshot(w,"letters");
                int joined=0;bool leisure=false,fought=false;
                var steps=new List<string>();
                for(int tick=0;tick<3*Year;tick++){
                    w.Advance(1);
                    if(leader.Party==party){
                        joined=Math.Max(joined,party.Members.Count-1);
                        if(steps.LastOrDefault()!=party.Stage.ToString())steps.Add(party.Stage.ToString());
                        leisure|=party.Stage==OutingStage.Pause;
                    }
                    fought|=leader.Encounter?.RaidLeader==leader.Id;
                    if(leader.Party==null&&w.ActiveDuels.Count==0)break;
                }
                Record(new{w.Seed,w.Tick,leader=leader.Id,target=target.Id,invited,free,joined,steps,leisure,fought,w.Raids,log.errors});
                Require(joined>0&&fought&&w.Raids==1,"没有走完成队、开战与结算");
                Test(leisure||log.errors.Count>0,"抢劫队尚在原任务时进入文娱阶段。","受邀时尚未加入，成队后走会合、围攻、交战。没有发现同队转文娱。");
            });
            RunCase("16","赠礼到场时原物已失",()=>{
                const int c=32*64+32;
                var w=new World(418,0,rules,new(rules.Default){
                    ["visitors"]=0,["plunder"]=0,["risk"]=0,["sectChance"]=0,["shopChance"]=0,["disciples"]=0
                },[Grass(418,0,64)]);
                var a=w.SpawnAt(0,c);var b=w.SpawnAt(0,c+2);
                foreach(var p in w.People){p.Until=p.Shop.Next=3*Year;w.Attune(p,Keep,1);}
                Meet(w,a,b,72,0);w.Groups();
                a.Type=14;a.NatureIds=[HeartId("慷慨")];b.Type=8;b.NatureIds=[HeartId("质朴")];
                a.Bag.AddPaper(Design.Ward,0,3,20);
                var o=new Outing{Leader=a.Id,Origin=a.Site,Destination=a.Site,Kind=OutingKind.Gift,Gift=w.OfferedGiftName(a,b),Asked=[b.Id]};
                var frame=a.Mind.Begin();w.Observe(a,frame);frame.Choice=Invite;w.SendOuting(a,o,frame);
                w.Advance(o.Deadline-w.Tick);
                Require(o.Gift!=""&&b.Moving&&b.Party==o,"没有承诺礼物并启程");
                var clone=Storage.Decode(Storage.Encode(w),rules);
                var other=clone.Get(a.Id)!;other.Bag.Papers.Clear();
                for(int i=0;i<Year&&a.Party!=null;i++)w.Advance(1);
                clone.Advance(w.Tick-clone.Tick);
                bool delivered=b.Bag.Papers.Any(s=>s.Kind==Design.Ward);
                bool missing=clone.Get(b.Id)!.Bag.Papers.All(s=>s.Kind!=Design.Ward);
                long good=a.Mind.Ready[(int)Invite],empty=other.Mind.Ready[(int)Invite];
                Record(new{w.Tick,delivered,missing,good,empty,other.Why,success=a.Why});
                Require(delivered&&a.Party==null&&other.Party==null,"正常或失物分支未完成");
                if(!missing)Conclude(Error,"失物后仍凭空发放礼物。");
                else Inspect(good==empty&&empty>w.Tick,"物资和失败文案正确，邀约冷却与送礼成功一致。需要区分履约见面和成功赠礼。","物品、失败记录和任务结算有区别。");
            });
            RunCase("21","对方单向好感高时能否合谋劫掠",()=>{
                bool Plan(int own,int other){
                    var w=RaidWorld(796);var p=w.People[0];var target=w.People[4];Meet(w,p,target,0,0);
                    w.Link(p,target).Like=own;w.Link(target,p).Like=other;
                    Require(p.Demon<10&&p.Friend!=target.Id&&target.Friend!=p.Id,"有心魔豁免或已是好友");
                    bool blocked=w.ProtectedFrom(p,target);
                    bool invited=w.TryPlanRaid(p)&&p.Party?.Subject==target.Id;
                    Record(new{w.Seed,p.Id,target=target.Id,p.Demon,own,other,blocked,invited});
                    return invited;
                }
                Require(Plan(0,0)&&!Plan(56,0),"无好感或正向好感保护的对照不成立");
                Test(Plan(0,56),"反向好感 56 仍发出了针对该人的抢劫邀约，与《结伴与邀约》任一方超过 55 的保护口径冲突。","双向好感保护正常。");
            });
            BondCases();
        }
    }
}
