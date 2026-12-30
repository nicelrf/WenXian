using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    readonly List<V> huntMarks=[];
    void GatherHuntMarks(){
        huntMarks.Clear();
        if(zoom<1.1f||world.WildCombat.Count==0||terrainBrush!=null)return;
        foreach(var (v,a,_,flying) in agents){
            if(flying||!world.WildCombat.TryGetValue(a.Id,out var f)||f.LastTarget<=0||
               f.NextAttack+3<world.Tick&&f.Pack==null||world.BeastById(f.LastTarget) is not {Dead:<0} b||
               b.Map!=current)continue;
            huntMarks.Add(v-V.Down*PersonSize*18);
            huntMarks.Add(v-V.Down*PersonSize*29);
            if(f.Pack is {} pack&&pack.Map==current)foreach(var pet in pack.Wolves)
                if(pet.Placed)huntMarks.Add(Screen(pet.X,pet.Y)-V.Down*PersonSize*7);
            if(huntMarks.Count>=48)break;
        }
    }

    bool DrawHunter(Actor a,WildFighter f,V foot,float size){
        if(a.Child||a.Encounter!=null||a.BusyField||a.Passenger||a.AirStep>=0||zoom<.34f)return false;
        if(f.Pack is {} pack&&pack.Map==current&&world.BeastById(f.LastTarget) is {} beast&&
           DrawHuntPack(a,pack,beast,foot,size))return true;
        var attack=f.Attack??f.Contact;
        if(attack==null||attack.Map!=current)return false;
        var s=attack.Shot;double now=WildTime;
        if(now<s.Start||now>=s.Release+3||s.Blow.Move==World.Stomp)return false;
        int stage=MapWardrobe.Stage(a.Age(world.Tick),a.AppearanceShare(world.Tick)>=.7);
        if(stage<2)return false;
        bool east=s.AimX>=s.FromX;
        float phase=CastPose(s,now);
        var post=new Fighter(foot,foot,east,false,false);
        rendered.Add((foot,a.Id,false));
        if(a.Devil)batch.Draw(art.Glow,foot-V.Down*14*size,size,new Color("b61b23a8"));
        if(f.Struck+3>now)batch.Draw(art.Glow,foot-V.Down*15*size,size,new Color(1,.34f,.13f,(float)(f.Struck+3-now)*.22f));
        if(!PaintExchange(a,s,phase,stage,post,size,now)){
            float yaw=(float)Math.Atan2(s.AimX-s.FromX,(s.FromY-s.AimY)/.6);
            DrawLand(world.OutfitOf(a),stage,foot,size,yaw,AirPose.Track(244,12,phase*11,false),
                a.Devil,a.Wearing(BodySlot.Weapon),Grouped(a));
        }
        return true;
    }

    // Draw the actual pets, including recovery between bites. The keeper
    // swings the staff toward the patient or pack, never at the quarry.
    bool DrawHuntPack(Actor a,HuntPack pack,WildBeast b,V foot,float size){
        if(a.Wolves==null||world.WolfPresent(a)||a.Id!=selected&&(zoom<.82f||agents.Count>=1200))return false;
        double now=WildTime;
        var foe=BeastFoot(b);
        V goal=foe;
        bool first=pack.Release==0&&now<pack.Called+5;
        double start=first?pack.Called:pack.Release-4;
        bool casting=b.Dead<0&&World.HasStaff(a)&&(first||pack.Release>0&&now<pack.Release+3);
        float phase=(float)Math.Clamp((now-start)/7,0,1);
        var fx=attackEffects??=new();
        if(!casting)return false;
        var patient=pack.Wolves.Find(pet=>pet.Placed&&(pack.Heal==0||pack.Heal==pet.Number));
        if(patient!=null){
            var at=patient.At(world.Tick,CombatFraction);
            goal=Screen(at.X,at.Y)-V.Down*8*size;
        }
        int stage=MapWardrobe.Stage(a.Age(world.Tick),a.AppearanceShare(world.Tick)>=.7);
        if(stage<2)return false;
        rendered.Add((foot,a.Id,false));batch.Flush();
        float yaw=(float)Math.Atan2(goal.X-foot.X,(foot.Y-goal.Y)/.6);
        var staff=Sky.Arm(world.OutfitOf(a),stage,Armory.Staff,a.Wearing(BodySlot.Weapon)!.Info,foot,size,
            goal.X>=foot.X,yaw,a.Devil,phase,0);
        Sky.Submit(batch);
        var hue=pack.Heal>0?new Color("83ffaece"):new Color("ffcc72da");
        batch.Draw(art.Glow,staff.Tip,size*.86f,hue);
        if(!first&&patient!=null){
            batch.Flush();
            fx.Healing(staff.Tip,goal,size,phase,pack.Heal==0);fx.Submit(GetCanvasItem());
        }
        return true;
    }

    void DrawHuntEffects(int id,HuntCast cast){
        if(cast.Map!=current)return;
        var s=cast.Shot;
        double now=WildTime;
        if(now<s.Start||s.Resolved>0&&now>=s.Resolved+3)return;
        var from=Screen(s.FromX,s.FromY);var aim=Screen(s.AimX,s.AimY);
        float radius=(float)s.Radius*zoom,size=PersonSize,pad=Math.Max(radius,54*size);
        if(Math.Max(from.X,aim.X)<ViewLeft-pad||Math.Min(from.X,aim.X)>ViewRight+pad||
           Math.Max(from.Y,aim.Y)<ViewTop-pad||Math.Min(from.Y,aim.Y)>ViewBottom+pad)return;
        var fx=attackEffects??=new();
        fx.FightView(0,selected==id,false);
        var color=CastHue(s,false);
        var lift=V.Up*19*size;
        int action=WeaponAction(s.Blow,out var weapon);
        bool high=Formula.Relics.TryGetValue(s.Blow.Move,out var design)&&s.RelicId!=0;
        if(s.Resolved>0){
            float age=(float)((now-s.Resolved)/3);
            var at=Screen(s.X,s.Y);
            if(!s.Miss&&s.Kind!=CastKind.Ground&&beastBounds.TryGetValue(s.AimedAt,out var box)){
                // Keep the flash at the near side of a large model instead of
                // jumping from the point of contact to the far side of its torso.
                var radius2=box.Size*.36f;
                at=(at+lift).Clamp(box.GetCenter()-radius2,box.GetCenter()+radius2)-lift;
            }
            if(s.Kind==CastKind.Melee&&action>=0&&age<.64f){
                fx.Missile(from+lift,at+lift,1,size,action,weapon,s.Blow,color,(1-age/.64f)*(s.Miss?.32f:.82f));
                fx.Submit(GetCanvasItem());
            }
            if(high&&!s.Miss){
                fx.HighBurst(design,s.Kind==CastKind.Ground?at:at+lift,size,radius,age,s.MirrorFlare);
                fx.Submit(GetCanvasItem());
                if(s.Kind==CastKind.Ground)foreach(int victim in s.Victims){
                    if(!beastBounds.TryGetValue(victim,out var r))continue;
                    if(design==Design.ThunderFlags){
                        fx.HighBurst(design,r.GetCenter(),size,radius,age,true,victim);
                        fx.Submit(GetCanvasItem());
                    }
                    fx.FieldContact(r.GetCenter()+V.Down*(18*size),size,r.GetCenter()-at,s.Blow,color,age);
                    fx.Submit(GetCanvasItem());
                }
            }
            fx.Contact(at,size,s.AimX>=s.FromX,action,weapon,s,color,age,radius,high&&s.Kind==CastKind.Ground);
            fx.Submit(GetCanvasItem());
            return;
        }
        if(now<s.Release){
            float charge=(float)((now-s.Start)/(s.Release-s.Start));
            if(s.Kind==CastKind.Ground&&zoom>.42f){
                fx.ReadWindup(s.Kind,from,aim,radius,zoom,charge,1);
                fx.Submit(GetCanvasItem());
            }
            if(high){
                fx.HighWind(design,from+lift,aim,size,radius,charge);fx.Submit(GetCanvasItem());
            }else if(s.Kind==CastKind.Ground&&now>s.Release-3){
                fx.Descend(aim,size,color,(float)(1-(s.Release-now)/3),s.Blow.Move);
                fx.Submit(GetCanvasItem());
            }
            return;
        }
        if(s.Kind!=CastKind.Bolt)return;
        // The shot starts at the recorded release point, not at the walking hunter.
        float travel=(float)Math.Clamp((now-s.Release)/Math.Max(1,s.End-s.Release),0,1);
        var point=from.Lerp(aim,travel)+lift;
        if(high)fx.HighBolt(design,from+lift,point,size,travel);
        else fx.Missile(from+lift,point,travel,size,action,weapon,s.Blow,color);
        fx.Submit(GetCanvasItem());
    }
}
