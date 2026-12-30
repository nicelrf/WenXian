using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Every screen-space consumer shares the same sample, including occlusion,
    // selection and followers. Nothing here moves an actor or aims a strike.
    readonly record struct Fighter(V Foot,V Home,bool East,bool Resting,bool Red,CombatBody? Body=null);
    readonly Dictionary<int,Fighter> formation=[];
    readonly List<V> visibleFighters=[];
    readonly List<Rect2> duelClearings=[];
    readonly record struct FightWolfView(Actor Owner,WolfFoot Foot,SpiritWolf Wolf,V Point,V Step,V Aim,float Alpha,long Blessed);
    readonly List<FightWolfView> fightWolfViews=[];
    readonly List<(Manifestation Aura,V Foot)> divineWolfViews=[];
    int fightWolfCursor;
    int divineWolfCursor;
    // A paused save has no fractional remainder. Show its last committed
    // position and hold that sample through resume, never back up a frame.
    long snappedBattleTick=long.MinValue;
    float CombatFraction {
        get {
            if(speed==0&&carry==0)snappedBattleTick=world.Tick;
            return snappedBattleTick==world.Tick?1:(float)Math.Clamp(carry,0,1);
        }
    }
    V BattlefieldPoint(CombatBody b)=>new V((float)b.PrevX,(float)b.PrevY).Lerp(new((float)b.X,(float)b.Y),CombatFraction);
    V ProjectilePoint(SkillCast cast)=>Screen(cast.PrevX,cast.PrevY).Lerp(Screen(cast.X,cast.Y),CombatFraction);
    V? AtFormation(Actor a)=>a.Encounter is {Live:{} battle,Chase:null} d?
        BattlefieldPoint(a.Id==d.First?battle.A:battle.B):null;
    bool TrackBattle(Actor a){
        if(a.Encounter is not {Live:{} live,Chase:null})return false;
        var p=BattlefieldPoint(live.A);
        var q=BattlefieldPoint(live.B);
        var span=(p-q).Abs();
        // Preserve manual wide views. A close follow may need to pull back
        // for the other fighter, leaving room above the bottom-left HUD.
        zoom=Math.Min(zoom,Math.Min(800/(span.X+55),356/(span.Y+51)));
        camera=(p+q)*.5f+new V(FollowOffset/zoom,55/zoom-20);
        return true;
    }
    void GatherFormation(){
        formation.Clear();visibleFighters.Clear();duelClearings.Clear();
        GatherMarchers();
        // A stray shot has an emitter and a trajectory even when no duel was started.
        if(world.Openings is {} openings)foreach(var attack in openings){
            if(world.Get(attack.Owner) is not {} actor||actor.Encounter!=null||world.OnMap(actor)!=current)continue;
            var body=attack.Body;
            if(body.Cast==null&&body.Pack==null)continue;
            var sample=world.DisplayMotion(actor,CombatFraction);
            var foot=Screen(sample.X,sample.Y);
            formation[actor.Id]=new(foot,foot,body.East,false,true,body);
            if(zoom>=.6f&&foot.X>=-60&&foot.Y>=-10&&foot.X<1500&&foot.Y<1080)
                visibleFighters.Add(foot);
        }
        foreach(var d in world.ActiveDuels){
            if(d.Live is not {} live||d.Chase!=null||world.Area[d.Site]!=current)continue;
            bool red=d.Unit?.Red??true;
            if(d.Unit==null&&d.CampaignId!=0)foreach(var c in world.Campaigns)if(c.Id==d.CampaignId){red=c.SideA.Contains(d.First);break;}
            var site=world.Sites[d.Site];
            var home=Screen(site.X,site.Y);
            Insert(d.First,live.A,red);
            // A field entry belongs to one fighter. B is a mutable view of
            // another fighter's body. Four attackers can share that same B.
            if(d.Unit==null)Insert(d.Second,live.B,!red);
            // In a group robbery each combatant has its own entry even though
            // there is no campaign. Its current target may be drawn later.
            if(d.Unit==null&&d.CampaignId==0&&zoom>=.34f){
                var bounds=new Rect2(formation[d.First].Foot,V.Zero).Expand(formation[d.Second].Foot);
                if(live.A.Cast is {} a)bounds=bounds.Expand(Screen(a.AimX,a.AimY));
                if(live.B.Cast is {} b)bounds=bounds.Expand(Screen(b.AimX,b.AimY));
                if(bounds.Grow(100*zoom).Intersects(displayBounds))duelClearings.Add(bounds);
            }
            void Insert(int id,CombatBody b,bool first){
                var p=BattlefieldPoint(b);
                var foot=Screen(p.X,p.Y);
                formation[id]=new(foot,home,b.East,false,first,b);
                if(zoom>=.6f&&foot.X>=-60&&foot.Y>=-10&&foot.X<1500&&foot.Y<1080){
                    visibleFighters.Add(foot);
                    // Fade trees over actual contacts, never clear a strip to the gate.
                    if(d.Unit is {Out:false})duelClearings.Add(new Rect2(foot,V.Zero));
                }
            }
        }
    }
    // A dense forest can stack five or six translucent crowns over both
    // participants. Fade whole decorative trees along the duel, with a soft
    // edge that moves with the footwork. Never remove clickable structures.
    float DuelFoliage(in Prop p){
        if(p.Canopy||duelClearings.Count==0||p.Site>=0||p.House!=null||p.Ore!=null||p.Market>=0||
            p.Retreat>=0||p.Gate||p.Mark!=null||p.Light||p.Shadow<=0)return 1;
        var left=p.Foot-p.Sprite.Pivot*p.Scale;
        var right=left+p.Sprite.Size*p.Scale;
        float opacity=1;
        foreach(var lane in duelClearings){
            float x=Math.Max(left.X-lane.End.X,lane.Position.X-right.X);
            float y=Math.Max(left.Y-lane.End.Y,lane.Position.Y-20*zoom-right.Y);
            float distance=Math.Max(x,y);
            if(lane.Size==V.Zero){
                // A marcher is a single foot sample. Keep the trees behind
                // the column and let those in front fade over several steps.
                if(distance>=35*zoom||lane.Position.Y>p.Foot.Y)continue;
                float edge=Mathf.SmoothStep(2*zoom,35*zoom,distance);
                opacity=Math.Min(opacity,Mathf.Lerp(.23f,1,edge));
            }else{
                if(distance<=11*zoom)return 0;
                if(distance<39*zoom)opacity=Math.Min(opacity,Mathf.SmoothStep(11*zoom,39*zoom,distance));
            }
        }
        return opacity;
    }
    bool CoversBattle(Prop p){
        if(p.FixedNature||p.Ore!=null||visibleFighters.Count==0||p.Shadow<=0)return false;
        float width=p.Mark==null?p.Sprite.Size.X*p.Scale:80*p.Scale;
        float height=p.Mark==null?p.Sprite.Size.Y*p.Scale:120*p.Scale;
        foreach(var foot in visibleFighters){
            var d=p.Foot-foot;
            if(d.Y<=0||d.Y>height||Math.Abs(d.X)>width)continue;
            if(Covers(p,foot-V.Down*(31*PersonSize))||Covers(p,foot-V.Down*(17*PersonSize)))return true;
        }
        return false;
    }
    bool DrawCombatant(Actor a,V foot,float size){
        if(!formation.TryGetValue(a.Id,out var post)||post.Resting)return false;
        int stage=MapWardrobe.Stage(a.Age(world.Tick),a.AppearanceShare(world.Tick)>=.7);
        if(stage<2)return false;
        var b=post.Body;
        var held=b?.Cast;
        var facing=post.East?Facing.East:Facing.West;
        var step=b==null?V.Zero:new V((float)(b.X-b.PrevX),(float)(b.Y-b.PrevY));
        bool moving=step.LengthSquared()>.12f;
        bool dodge=moving&&b!.DodgeUntil>0&&b.DodgeUntil>CombatTime&&b.DodgeUntil<=world.Tick+4;
        if(a.Devil)batch.Draw(art.Glow,foot-new V(0,14*size),size,new Color("b61b23a8"));
        bool withdrawn=a.Encounter?.Unit?.Out==true;
        if(!withdrawn&&zoom>.56f)batch.Draw(art.Shade,foot,size*.40f,post.Red?new Color("ff844bba"):new Color("4debf9af"));
        V? healingAt=null;
        if(!withdrawn&&b?.Pack is {Deployed:true} pack&&(b.HealRelease>0||b.LastHeal>0&&CombatTime<b.LastHeal+3)){
            var patient=pack.Wolves.Find(w=>w.Placed&&(b.HealWolf==0||w.Number==b.HealWolf));
            if(patient!=null){var at=patient.At(world.Tick,CombatFraction);healingAt=Screen(at.X,at.Y)-V.Down*7*size;}
        }
        rendered.Add((foot,a.Id,false));
        // Once the shot leaves the hand, its emitter can run elsewhere. Never
        // drag the weapon's effect or its target along with the new position.
        bool windup=held!=null&&CombatTime<held.Release;
        bool struck=b!=null&&b.HitUntil>0&&CombatTime>=b.HitUntil-3&&CombatTime<b.HitUntil;
        if(withdrawn&&a.Encounter?.Unit is ({Fleeing:true,Escaped:false} or {Disengaged:true})&&(!struck||moving)){
            float yaw=FaceActor(a,moving?Mathf.Atan2(step.X,-step.Y/.6f):(post.East?1:-1)*Mathf.Pi/2);
            if(moving)RunDust(a,foot,size,step.Normalized(),true);
            ArmedStride(a,foot,size,stage,yaw,moving);
            return true;
        }
        if(withdrawn&&!struck&&a.Encounter?.Unit is {} removed){
            if(removed.Escaped){
                // The actor's released projectiles are still live. Do not
                // leave a motionless decoy at the place of a burrow escape.
                float blur=1-Mathf.SmoothStep(2,6,(float)(CombatTime-removed.LastHitAt));
                if(blur>.01f)batch.Draw(art.Glow,foot,size*blur,new Color("ffcd7e94"));
                rendered.RemoveAt(rendered.Count-1);
                return true;
            }
            WoundedPose(a,stage,foot,size,Math.Max(0,CombatTime-removed.LastHitAt-2.35));
            return true;
        }
        bool summoning=b?.Pack is {} summoned&&CombatTime<summoned.Called+5&&!moving;
        if(!withdrawn&&b!=null&&(summoning||World.HasStaff(a)&&(b.HealRelease>0||!moving&&!struck&&b.LastHeal>0&&CombatTime<b.LastHeal+3))){
            bool boost=!summoning&&b.HealWolf==0;
            float progress=summoning?(float)Math.Clamp((CombatTime-b.Pack!.Called)/5,0,1):
                b.HealRelease>0?Mathf.Clamp(1-(float)(b.HealRelease-CombatTime)/4,0,1)*7/15:
                (7+8*Mathf.Clamp((float)(CombatTime-b.LastHeal)/3,0,1))/15;
            V goal=healingAt??(a.Encounter is {Live:{} liveSummon} dSummon?
                Screen((a.Id==dSummon.First?liveSummon.B:liveSummon.A).X,(a.Id==dSummon.First?liveSummon.B:liveSummon.A).Y):
                foot+V.Right*(post.East?1:-1));
            float yaw=Mathf.Atan2(goal.X-foot.X,(foot.Y-goal.Y)/.6f);
            var hue=new Color(summoning?"bdedff":boost?"ffcf72":"83ffae");
            batch.Flush();
            V hand=foot-V.Down*(18*size);
            if(World.HasStaff(a)){
                hand=Sky.Arm(world.OutfitOf(a),stage,Armory.Staff,a.Wearing(BodySlot.Weapon)!.Info,foot,size,
                    goal.X>=foot.X,yaw,a.Devil,progress,0).Tip;
                Sky.Submit(batch);
            }else DrawLand(world.OutfitOf(a),stage,foot,size,yaw,AirPose.Track(244,12,progress*11,false),a.Devil,null,Grouped(a));
            batch.Draw(art.Glow,hand,size*.86f,hue);
            if(summoning||healingAt!=null){
                batch.Flush();
                var fx=attackEffects??=new();
                if(summoning)fx.HandSeal(hand,size,progress,hue);
                else fx.Healing(hand,goal,size,progress,boost);
                fx.Submit(GetCanvasItem());
            }
            return true;
        }
        // On a trade, both releases are real. Preserve the first contact
        // before showing recoil, even when HitUntil starts on that tick.
        bool contact=held!=null&&CombatTime>=held.Release&&CombatTime<held.Release+.82&&
            (held.SpellForm>0||WeaponAction(held.Blow,out _) is >=0 and <10);
        bool casting=held!=null&&(windup||contact||!struck&&CombatTime<held.Release+3);
        bool followThrough=casting&&held!.Kind==CastKind.Melee&&WeaponAction(held.Blow,out _) is >=0 and <10;
        bool leaving=moving&&!windup&&(dodge||held==null||!followThrough&&CombatTime>=held.Release+1.3);
        if(leaving&&!dodge&&!struck&&(b!.SpacingStep||a.Encounter?.Unit is {Support:>0})){
            if(b.SpacingStep&&a.Fatigue<1)RunDust(a,foot,size,step.Normalized(),false);
            ArmedStride(a,foot,size,stage,FaceActor(a,Mathf.Atan2(step.X,-step.Y*2)),true);
            return true;
        }
        if((leaving||!casting)&&ArmedGuard(a,post,stage,size,step,dodge,struck))return true;
        if(leaving&&!(struck&&b!.SpacingStep)){
            if(dodge&&zoom>.62f)batch.Draw(art.Glow,foot-step*zoom*.6f-new V(0,10*size),.77f*size,new Color("85f9f799"));
            var gait=dodge?Gait.Run:Gait.Travel;
            var outfit=world.OutfitOf(a);
            bool group=Grouped(a);
            var body=Sky.Model(outfit,stage,group?agents.Count>=1200?1:2:0);
            double phaseInSteps=CombatStride(a,b!,body,gait);
            var poseInSteps=AirPose.Track(StrideBank.Walk+(int)gait*StrideBank.Frames,StrideBank.Frames,phaseInSteps*StrideBank.Frames);
            float heading=FaceActor(a,Mathf.Atan2(step.X,-step.Y/.6f));
            DrawLandModel(body,outfit.Dye,foot,size,heading,poseInSteps,a.Devil,a.Wearing(BodySlot.Weapon),group);
            return true;
        }
        float phase=held==null?0:CastPose(held,CombatTime);
        if(casting&&PaintExchange(a,held!,phase,stage,post,size))return true;
        var pose=casting?AirPose.Track(244,12,phase*11,false):
            struck?AirPose.Track(256,12,12-(b!.HitUntil-CombatTime)*3,false):AirPose.Track(236,8,CombatTime*.49+a.Id);
        float angle=(post.East?1:-1)*Mathf.Pi*.5f;
        if(casting)angle=(float)Math.Atan2(held!.AimX-held.FromX,(held.FromY-held.AimY)/.6);
        else if(b!=null&&a.Encounter is {Live:{} live} fight){
            var delta=BattlefieldPoint(a.Id==fight.First?live.B:live.A)-BattlefieldPoint(b);
            if(delta.LengthSquared()>1)angle=Mathf.Atan2(delta.X,-delta.Y/.6f);
        }
        var look=world.OutfitOf(a);
        var view3=FlightStage.Camera(angle);
        if(Grouped(a)&&zoom<=.56f){
            DrawLand(look,stage,foot,size,angle,pose,a.Devil,a.Wearing(BodySlot.Weapon),true);return true;
        }
        var model=Sky.Model(look,stage);
        var palm=Sky.Point(model,pose,view3);
        Sky.OnFoot(batch,model,look.Dye,a.Devil,a.Wearing(BodySlot.Weapon),foot,size,view3,pose);
        if(windup&&zoom>.56f)
            batch.Draw(art.Glow,foot+palm*size,size*(.22f+phase),new Color(CastHue(held!,post.Red),.84f));
        return true;
    }
    static float CastPose(SkillCast s,double now){
        const float release=7f/15;
        if(now<s.Release)return release*(float)Math.Clamp((now-s.Start)/Math.Max(1,s.Release-s.Start),0,1);
        return release+(1-release)*(float)Math.Clamp((now-s.Release)/3,0,1);
    }
    void GatherFightWolves(){
        fightWolfViews.Clear();fightWolfCursor=0;
        divineWolfViews.Clear();divineWolfCursor=0;
        if(zoom<.34f||terrainBrush!=null)return;
        double now=CombatTime;
        foreach(var owner in world.WolfGodKeepers){
            if(owner.Encounter?.Unit?.Out==true||world.AuraOf(owner) is not {Wolf:{Placed:true} wolf} aura||aura.Map!=current)continue;
            var at=wolf.At(world.Tick,CombatFraction);V foot=Screen(at.X,at.Y);
            float pad=140*zoom;
            if(displayBounds.Grow(pad).HasPoint(foot))divineWolfViews.Add((aura,foot));
        }
        divineWolfViews.Sort((a,b)=>a.Foot.Y.CompareTo(b.Foot.Y));
        foreach(var (id,keeper) in formation){
            if(keeper.Body?.Pack is not {Deployed:true} pack||world.Get(id) is not {} a||
               a.Encounter?.Unit?.Out==true||world.WolfPresent(a)||world.CombatPack(a) is not {Count:>0} wolves)continue;
            bool dense=id!=selected&&formation.Count>=12&&zoom<1.1f;
            V aim=formation.TryGetValue(pack.Target,out var foe)?foe.Foot:
                keeper.Foot+V.Right*(keeper.East?1:-1)*100*zoom;
            foreach(var pet in pack.Wolves){
                float alpha=(float)Math.Clamp(now-pack.Called-3-pet.Slot,0,1);
                if(Add(a,wolves,pet,aim,alpha,pet.Blessed)&&dense)break;
            }
        }
        foreach(var (id,fighter) in world.WildCombat){
            if(fighter.Pack is not {} pack||pack.Map!=current||world.Get(id) is not {Encounter:null} owner||
               owner.Wolves is not {} wolves||world.WolfPresent(owner)||id!=selected&&(zoom<.82f||agents.Count>=1200)||
               world.BeastById(fighter.LastTarget) is not {} beast||beast.Map!=current)continue;
            V aim=BeastFoot(beast);
            float fade=beast.Dead<0?1:(float)Math.Clamp(1-(now-beast.Dead)/4,0,1);
            for(int i=0;i<pack.Wolves.Count;i++){
                float alpha=fade*(float)Math.Clamp((now-pack.Called-3-i)*.8,0,1);
                Add(owner,wolves,pack.Wolves[i],aim,alpha,pack.Blessed);
            }
        }
        foreach(var duel in world.ActiveDuels){
            if(duel.Chase==null||world.Area[duel.Site]!=current)continue;
            AddPursuit(duel.First,duel);AddPursuit(duel.Second,duel);
        }
        fightWolfViews.Sort((a,b)=>a.Point.Y.CompareTo(b.Point.Y));

        void AddPursuit(int id,Duel duel){
            if(world.Get(id) is not {Wolves:{} wolves,PursuitWolves:{} pack} owner||!ReferenceEquals(owner.Encounter,duel)||
               id!=selected&&(zoom<1.1f||agents.Count>=1200)||world.WolfPresent(owner))return;
            foreach(var pet in pack)if(Add(owner,wolves,pet,V.Zero,1,0)&&id!=selected&&zoom<1.7f)break;
        }
        bool Add(Actor owner,List<SpiritWolf> wolves,WolfFoot pet,V aim,float alpha,long blessed){
            if(!pet.Placed||alpha<=0||wolves.Find(w=>w.Number==pet.Number) is not {} wolf)return false;
            var start=pet.At(world.Tick,0);
            V from=Screen(start.X,start.Y),to=Screen(pet.X,pet.Y),foot=from.Lerp(to,CombatFraction);
            if(foot.X< -60||foot.Y< -60||foot.X>1500||foot.Y>960)return false;
            fightWolfViews.Add(new(owner,pet,wolf,foot,to-from,aim,alpha,blessed));
            return true;
        }
    }
    void DrawFightWolves(ref int next,float depth,float size){
        while(true){
            float fight=fightWolfCursor<fightWolfViews.Count?fightWolfViews[fightWolfCursor].Point.Y:float.PositiveInfinity;
            float divine=divineWolfCursor<divineWolfViews.Count?divineWolfViews[divineWolfCursor].Foot.Y:float.PositiveInfinity;
            if(Math.Min(fight,divine)>depth)break;
            double now=CombatTime;
            if(divine<fight){
                var (aura,point)=divineWolfViews[divineWolfCursor++];
                DrawWildDepth(ref next,point.Y);
                DrawPropsTo(ref next,point.Y);
                batch.Stride=V.Zero;
                DivineWolf(aura,size,(float)Math.Max(0,now-aura.Start));
                continue;
            }
            var (a,pet,wolf,foot,step,target,alpha,blessed)=fightWolfViews[fightWolfCursor++];
            DrawWildDepth(ref next,foot.Y);
            DrawPropsTo(ref next,foot.Y);
            batch.Stride=step;
            bool detailed=zoom>=1.1f||a.Id==selected;
            bool running=step.LengthSquared()>.01f;
            long contactTick=pet is FightWolf bite?bite.Contact:pet is HuntWolf hunt?hunt.Contact:-1;
            double biteAge=contactTick<0?99:now-contactTick;
            bool biting=biteAge is >=-1 and <2;
            var contact=biting&&pet is FightWolf fightPet?Screen(fightPet.ContactX,fightPet.ContactY):target;
            V move=biting?contact-foot:running?step:target==V.Zero?V.Zero:target-foot;
            var facing=Motion.Direction(move.X,move.Y,a.Facing);
            float scale=size*(.72f+wolf.Level*.017f);
            if(world.Wild)KeepVisible(foot-V.Down*12*scale);
            batch.Draw(art.Shade,foot,scale*.5f,new Color(footShadow,footShadow.A*alpha));
            float pounce=biting?(float)(.5+(biteAge<0?.5:.25)*biteAge):-1;
            var from=pet.At(world.Tick,0);
            double length=World.WolfDistance(pet.X-from.X,pet.Y-from.Y);
            double cycle=running?(pet.Travel-length*(1-CombatFraction))/42:now*.06+pet.Number*.25;
            Sky.Companion(batch,foot,scale,facing,cycle,running,alpha,pounce);
            if(blessed>now&&detailed)batch.Draw(art.Glow,foot-V.Down*6*scale,.66f*scale,new Color("ffc45e72"));
            if(biteAge is >=0 and <2.5){
                float glow=1-(float)(biteAge/2.5);
                batch.Draw(art.Glow,contact-V.Down*10*size,.85f*size,new Color(1,.63f,.22f,glow));
            }
            double health=pet is FightWolf {SparHealth:>0} practice?practice.SparHealth:wolf.Health;
            if(detailed&&(health<1||a.Id==selected)){
                float width=19*scale,top=foot.Y-18*scale;
                Fill(foot.X-width/2,top,width,3,new Color("242725df"));
                Fill(foot.X-width/2+1,top+1,(width-2)*(float)health,1,
                    new Color(pet is FightWolf {Hurt:>=0} struck&&now-struck.Hurt<2?"ff9971":"88ebbc"));
            }
        }
    }
}
