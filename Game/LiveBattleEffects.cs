using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Both movers and missiles are sampled between the two most recent
    // committed positions. The hit flash starts when the sample reaches
    // the resolved position, not when the move is chosen.
    double CombatTime=>world.Tick-1d+CombatFraction;
    static Color CastHue(SkillCast s,bool red)=>MoveBase(s.Blow.Move) switch{
        "火球术" or "火球符" or "爆炎符" or "焚天火雨"=>new("ff6b2e"),
        "落雷术" or "落雷符"=>new("cda9ff"),"冰锥术"=>new("86eaff"),
        _=>red?new("ff9152"):new("47e3ec")
    };
    readonly List<V> battleLabels=[];
    void BattleCaption(V at,string caption,Color color,float alpha){
        if(at.X<22||at.X>1418||at.Y<182||at.Y>816||alpha<=0)return;
        int font=zoom>2.18f?17:14;
        float w=font*2+7;
        for(int i=0;i<3;i++){
            bool crowded=false;
            foreach(var p in battleLabels)
                if(Abs(at.X-p.X)<w&&Abs(at.Y-p.Y)<font+3){crowded=true;break;}
            if(!crowded)foreach(var p in visibleFighters)
                if(Abs(at.X-p.X)<w*.5f+8*PersonSize&&Abs(at.Y-p.Y+31*PersonSize)<9*PersonSize){crowded=true;break;}
            if(!crowded)break;
            if(i==2)return;
            at.X+=i==0?w:-2*w;
        }
        battleLabels.Add(at);
        T(at.X+1,at.Y+1,caption,font,new Color(.07f,.12f,.16f,alpha),w,1);
        T(at.X-1,at.Y-1,caption,font,new Color(.13f,.12f,.17f,alpha),w,1);
        T(at.X,at.Y,caption,font,new Color(color,alpha),w,1);
    }
    readonly AttackEffects distantEffects=new();
    // Contact is presented one simulation tick late. Keep the resolved
    // strike and its recorded victims through that interval, even when
    // the caster immediately leaves the encounter to give chase.
    readonly List<(int Id,SkillCast Cast,Duel? Owner,bool Red)> contacts=[];
    readonly HashSet<SkillCast> contactKeys=[];
    World? contactWorld;
    int contactMap;
    void DrawBattleEffects(bool ground){
        if(contactWorld!=world||contactMap!=current||!VisibleExchanges){
            contacts.Clear();contactKeys.Clear();contactWorld=world;contactMap=current;
        }
        if(!VisibleExchanges||formation.Count==0&&(ground||contacts.Count==0))return;
        if(!ground)battleLabels.Clear();
        bool wide=zoom<.34f||formation.Count>=160&&zoom<=.65f;
        if(wide)distantEffects.BeginDistant();
        var fx=attackEffects??=new();
        float size=PersonSize;
        double now=CombatTime;
        foreach(var (id,post) in formation){
            if(post.Body is not {} body)continue;
            bool focus=selected==id||selected!=0&&(body.Cast?.AimedAt==selected||
                world.Get(selected)?.Encounter is {} d&&(id==d.First||id==d.Second));
            if(wide&&!focus){
                if(body.Cast is {} shot){
                    V aimPoint=Screen(shot.AimX,shot.AimY);
                    V position=shot.Resolved>0&&now>=shot.Resolved?Screen(shot.X,shot.Y):ProjectilePoint(shot);
                    if(ground||!BehindWall(position,position-V.Down*(19*size)))
                        distantEffects.DistantCast(ground,shot,now,post.Red,shot.IsArrow?Screen(shot.FromX,shot.FromY):post.Foot,aimPoint,position,size,zoom);
                }
                continue;
            }
            fx.FightView(formation.Count,focus,post.Red);
            if(!ground&&body.VeilUntil>now&&body.VeilUntil>0&&!BehindWall(post.Foot,post.Foot-V.Down*(19*size))){
                fx.HighWard(Design.StarVeil,post.Foot+V.Up*(18*size),size,(float)Math.Clamp(1-(body.VeilUntil-now)/20,0,1));
                fx.Submit(GetCanvasItem());
            }
            if(!ground&&body.DodgeUntil>now&&body.DodgeUntil!=0&&body.DodgeUntil<=world.Tick+4&&zoom>.66f&&
                !BehindWall(post.Foot,post.Foot-V.Down*(19*size))){
                var dir=post.Foot-Screen(body.PrevX,body.PrevY);
                if(dir.LengthSquared()>.01f){
                    fx.Dash(post.Foot,dir,size);
                    fx.Submit(GetCanvasItem());
                }
                if(focus&&id!=selected&&formation.Count<8)
                    BattleCaption(post.Foot-V.Down*(42*size),"闪身",new Color("b9fffa"),1);
            }
            if(body.Cast is not {} s)continue;
            V aim=Screen(s.AimX,s.AimY),origin=Screen(s.FromX,s.FromY);
            float radius=(float)s.Radius*zoom;
            float pad=Max(56*size,radius);
            if(Max(aim.X,origin.X)<ViewLeft-pad||Min(aim.X,origin.X)>ViewRight+pad||
               Max(aim.Y,origin.Y)<ViewTop-pad||Min(aim.Y,origin.Y)>ViewBottom+pad)continue;
            float age=s.Resolved==0?-1:(float)(now-s.Resolved);
            Color hue=CastHue(s,post.Red);
            if(!ground&&s.Resolved>0&&age<2.95f&&contactKeys.Add(s))
                contacts.Add((id,s,world.Get(id)?.Encounter,post.Red));
            if(s.Blow.Move==World.Stomp)continue;
            if(ground){
                if(age>=0)continue;
                if(now<s.Start)continue;
                float charge=(float)Math.Clamp((now-s.Start)/Math.Max(1,s.Release-s.Start),0,1);
                bool launched=s.Kind==CastKind.Bolt&&now>=s.Release;
                V start=launched?ProjectilePoint(s):s.Kind==CastKind.Melee?post.Foot:origin;
                float left=launched?(float)Math.Clamp((s.End-now)/Math.Max(1,s.End-s.Release),0,1):1;
                fx.ReadWindup(s.Kind,start,aim,radius,zoom,charge,left,s.IsArrow&&(s.Manual||now<s.Release-BowSpec.LockTicks));
                fx.Submit(GetCanvasItem());
                if(now<s.Release&&(s.Rush||s.Counter)){
                    long onset=Math.Max(s.Start,s.Release-(s.Rush?3:2));
                    if(now>onset){
                        float k=(float)((now-onset)/(s.Release-onset));
                        V step=s.Rush?Screen(body.X,body.Y)-Screen(body.PrevX,body.PrevY):V.Zero;
                        fx.FootRush(post.Foot,aim,step,size,k,s.Counter);
                        fx.Submit(GetCanvasItem());
                    }
                }
                continue;
            }
            if(now<s.Release&&age<0){
                if(s.RelicId!=0&&Formula.Relics.TryGetValue(s.Blow.Move,out var art)){
                    V hub=s.Kind==CastKind.Ground?aim:origin;
                    if(now>=s.Start&&!BehindWall(hub,hub-V.Down*(19*size))){
                        fx.HighWind(art,origin+V.Up*(19*size),aim,size,radius,(float)((now-s.Start)/Math.Max(1,s.Release-s.Start)));
                        fx.Submit(GetCanvasItem());
                    }
                    continue;
                }
                if(s.Kind==CastKind.Ground&&s.Blow.Move!="震地"&&now>s.Release-3&&!BehindWall(aim,aim)){
                    fx.Descend(aim,size,hue,(float)(1-(s.Release-now)/3),s.Blow.Move);
                    fx.Submit(GetCanvasItem());
                }
                continue;
            }
            if(age>=0)continue;
            int action=WeaponAction(s.Blow,out var weapon);
            V at=ProjectilePoint(s);
            float flight=(float)Math.Clamp((now-s.Release)/Math.Max(1,s.End-s.Release),0,1);
            var lift=V.Up*(19*size);
            // Never paint a missile, a dash or a ground blast on a wall in
            // front of its actual position. Visible victims still react.
            bool covered=BehindWall(at,s.Kind==CastKind.Ground?at:at+lift);
            if(covered||s.Kind==CastKind.Ground&&BehindWall(aim,aim))continue;
            if(s.Kind==CastKind.Bolt&&!s.Blow.Move.StartsWith("唤狼",StringComparison.Ordinal)){
                if(s.RelicId!=0&&Formula.Relics.TryGetValue(s.Blow.Move,out var kind))fx.HighBolt(kind,origin+lift,at+lift,size,flight);
                else fx.Missile(origin+lift,at+lift,flight,size,action,weapon,s.Blow,hue);
                fx.Submit(GetCanvasItem());
            }else if(s.Kind==CastKind.Ground){
                if(s.RelicId!=0&&Formula.Relics.TryGetValue(s.Blow.Move,out var castArt)&&ForgeLaw.Is(castArt))
                    fx.HighWind(castArt,origin+lift,aim,size,radius,1);
                else fx.Descend(aim,size,hue,flight,s.Blow.Move);
                fx.Submit(GetCanvasItem());
            }
        }
        if(wide)distantEffects.Submit(GetCanvasItem());
        if(ground)return;
        for(int i=contacts.Count-1;i>=0;i--){
            var (id,s,owner,red)=contacts[i];
            float age=(float)(now-s.Resolved);
            if(age>=2.95f||world.Tick<s.Resolved){
                contactKeys.Remove(s);contacts.RemoveAt(i);continue;
            }
            if(age<0)continue;
            bool focus=selected==id||selected!=0&&(s.AimedAt==selected||
                world.Get(selected)?.Encounter is {} d&&(id==d.First||id==d.Second));
            if(wide&&!focus)continue;
            fx.FightView(formation.Count,focus,red);
            int action=WeaponAction(s.Blow,out var weapon);
            V at=Screen(s.X,s.Y),lift=V.Up*(19*size);
            bool covered=BehindWall(at,s.Kind==CastKind.Ground?at:at+lift);
            float radius=(float)s.Radius*zoom;
            Color hue=CastHue(s,red);
            float fade=age/3;
            // Empty ground gets dust, never a damage flash or a guard ring.
            if(!covered&&s.Kind==CastKind.Melee&&action>=0&&fade<.64f){
                var strike=Screen(s.PrevX,s.PrevY);
                fx.Missile(strike+lift,at+lift,1,size,action,weapon,s.Blow,hue,(1-fade/.64f)*(s.Miss?.32f:.82f));
                fx.Submit(GetCanvasItem());
            }
            // Duels record one target in the round, while field casts also store the
            // victim IDs. For a self-centred drum the footprint and victim never coincide.
            bool soloArea=s.Kind==CastKind.Ground&&s.RelicId!=0&&!s.Miss&&s.Victims.Length==0;
            bool areaHit=s.Kind==CastKind.Ground&&s.Victims.Length>0||soloArea;
            V captionPoint=at;
            if(!covered&&s.Blow.Move!=World.Stomp){
                if(s.RelicId!=0&&!s.Miss&&Formula.Relics.TryGetValue(s.Blow.Move,out var art)){
                    fx.HighBurst(art,s.Kind==CastKind.Ground?at:at+lift,size,radius,fade,s.MirrorFlare);
                    fx.Submit(GetCanvasItem());
                }
                fx.Contact(at,size,s.AimX>=s.FromX,action,weapon,s,hue,fade,radius,areaHit);
                fx.Submit(GetCanvasItem());
            }
            if(areaHit&&owner is {} caster){
                // Exactly one burst on the ground and a separate reaction
                // at each recorded impact. A moving victim must never drag
                // the sparks or the damage circle along after the hit.
                for(int n=caster.Rounds.Count-1;n>=0;n--){
                    var r=caster.Rounds[n];
                    if(r.Tick<s.Resolved)break;
                    if(r.Tick!=s.Resolved||r.CastAt!=s.Start||r.Miss)continue;
                    int source=soloArea&&r.Source==0?(r.SecondLeads?caster.Second:caster.First):r.Source;
                    if(source!=id)continue;
                    V foot=Screen(r.TargetX,r.TargetY);
                    if(BehindWall(foot,foot+lift))continue;
                    if(s.Blow.Move=="八方雷旗"){
                        fx.HighBurst(Design.ThunderFlags,foot,size,radius,fade,true,r.Target);
                        fx.Submit(GetCanvasItem());
                    }
                    if(soloArea)captionPoint=foot;
                    fx.FieldContact(foot,size,foot-at,soloArea?s.Blow:StrikeOf(r),hue,fade);
                    fx.Submit(GetCanvasItem());
                }
            }
            if(focus&&!covered){
                string label=s.Miss?"落空":s.HitWolf?s.Blow.Guard:s.Intercepted?action==8?"挡箭":"拦截":
                    s.Victims.Length>1?"波及":s.Blow.Escaped?"脱身":s.Blow.Loss>0?"命中":"格挡";
                Color color=s.Miss?new("ecf5ff"):s.Blow.Loss>0?new("ffe688"):new("9cfff2");
                BattleCaption(captionPoint-V.Down*((s.Miss?10:40)*size+fade*14),label,color,Min(1,(1-fade)*2));
            }
        }
    }
}

internal sealed partial class AttackEffects {
    // At map scale a combatant occupies about 20 pixels. Batch the short
    // warning, live projectile and contact at their actual simulated points.
    // A selected exchange still uses the full brushwork and captions.
    internal void BeginDistant(){basePoint=V.Zero;scale=V.One;vertices=indices=0;}
    internal void DistantCast(bool floor,SkillCast shot,double now,bool red,V foot,V aim,V at,float size,float zoom){
        var hue=red?Hot:Cool;
        var dir=Unit(aim-foot);
        if(floor){
            if(shot.Resolved>0&&now>=shot.Resolved||now<shot.Start)return;
            float r=(float)shot.Radius*zoom;
            if(shot.Kind==CastKind.Ground)Arc(aim,r,r*.6f,0,Mathf.Tau,1,hue,.48f);
            else if(now<shot.Release){
                float k=Sat((float)((now-shot.Start)/Math.Max(1,shot.Release-shot.Start)));
                float alpha=.32f+.44f*k;
                if(shot.IsArrow&&(shot.Manual||now<shot.Release-BowSpec.LockTicks))alpha*=.62f;
                Line(aim-dir*Math.Min(6,r),aim,1,hue,alpha);
            }
            return;
        }
        if(now<shot.Release)return;
        if(shot.Resolved==0||now<shot.Resolved){
            if(shot.Kind==CastKind.Bolt){
                V high=at-V.Down*(19*size);
                Shard(high,dir,7*size,.87f,hue,.87f);
                Shard(high+dir*size,dir,3*size,.5f,Chalk,.8f);
            }
            return;
        }
        float life=1-(float)(now-shot.Resolved)/3;
        if(life<=0)return;
        if(shot.Miss){Stamp(at,dir,4*size,2*size,Clay,.48f*life,Dust);return;}
        var point=at-V.Down*(12*size);
        Shard(point,dir,6*size,1.1f,hue,.8f*life);
        Shard(point,Across(dir),4*size,.63f,Chalk,.85f*life);
    }
    void MapPass(V origin,float z,Color hue){
        basePoint=origin;scale=new V(z,z);vertices=indices=0;
        small=z<1.1f;
        ink=new Ink(new("30324c"),hue,hue.Lightened(.58f),new Color("fffbe8"));
        rank=0;myth=false;style=-1;swell=1;
        flight=after=beat=travel=reach=0;
        imbued=close=false;
        head=end=grip=tip=V.Zero;
    }
    internal void Healing(V origin,V wolf,float z,float phase,bool empower=false){
        MapPass(origin,z,new Color(empower?"ffc45e":"48f0b6"));
        float bright=Ramp(phase,0,.18f)*(1-Ramp(phase,.65f,1));
        V goal=(wolf-origin)/z,mid=goal*.5f+new V(0,-11);
        Stroke(V.Zero,mid,goal,3.4f,ink.Body,.7f*bright,Smoke);
        Brush(V.Zero,mid,goal,.8f,ink.Light,.95f*bright);
        for(int i=0;i<7;i++){
            float t=(phase*1.8f+i/7f)%1;
            V p=mid*(2*t*(1-t))+goal*(t*t);
            Glint(p,V.Up,1.1f+.87f*Sin(t*PI),Pearl,bright);
        }
        Glow(goal,new V(11,9),ink.Body,.63f*bright);
        Arc(goal+V.Down*8,11,4,phase*Tau,phase*Tau+Tau,.79f,ink.Light,bright);
        for(int i=-1;i<=1;i++){
            float rise=(phase*2+Abs(i)*.45f)%1;
            V p=goal+new V(i*6,4-15*rise);
            Shard(p,Dir(-1.57f+i*.4f),2.1f,.84f,ink.Light,bright*Sin(rise*PI));
        }
    }
    internal void HandSeal(V at,float z,float phase,Color hue){
        MapPass(at,z,hue);
        float r=3+5*phase,a=Ramp(phase,.08f,.36f);
        Arc(V.Zero,r*.72f,r,0,Tau,.52f,ink.Light,a);
        for(int i=0;i<6;i++){
            V v=Dir(i*Tau/6+phase*2);
            V p=v*new V(r*.72f,r);
            Shard(p,v,1.5f,.55f,Pearl,a);
            Line(p,Dir((i+2)*Tau/6+phase*2)*new V(r*.72f,r),.31f,ink.Light,.72f*a);
        }
    }
    void MapWeapon(int action,Pattern? weapon){
        style=weapon?.Style==Armory.Gloves?12:action;
        if(weapon!=null){
            rank=weapon.Rank;myth=weapon.Myth;
            ink=Inks[myth?4+rank:(int)weapon.Focus];
            swell=myth?1.16f:.85f+.075f*rank;
        }else if(action is >=10 and <=12){
            rank=2;ink=Inks[action-1];
        }
    }
    internal void Dash(V foot,V dir,float z){
        MapPass(foot,z,new Color("c8fff9"));
        V d=Unit(dir),n=Across(d);
        for(int i=-1;i<=1;i++){
            var p=new V(0,-14+i*6);
            Brush(p-d*(22+i*3),p-d*13+n*3,p-d*4,.57f,ink.Light,.8f,.85f);
        }
    }
    internal void Missile(V from,V point,float progress,float z,int action,Pattern? weapon,ExchangeBlow blow,Color hue,float opacity=1){
        MapPass(V.Zero,1,hue);
        MapWeapon(action,weapon);
        var d=point-from;
        // The first part of a missile's path lies behind the archer's body
        // or the palm. Clip that section instead of sending a shaft backwards.
        float muzzle=(style is 2 or 3?19:style==8?10:7)*z;
        if(d.LengthSquared()<=muzzle*muzzle)return;
        from+=Unit(d)*muzzle;
        d=point-from;
        float dist=d.Length()/z;
        if(dist<.01f)return;
        small=z<1.25f;
        imbued=blow.Move.EndsWith("·注灵",StringComparison.Ordinal);
        travel=opacity*(1-.19f*crowd);flight=style==8&&dist<18?1:Max(.03f,progress);beat=7+3*flight;
        head=new V(dist,0);
        end=head/flight;
        reach=Sat(end.X/20);
        relic=Formula.Relics.TryGetValue(blow.Move,out var design)?Formula.All[(int)design].Form:RelicForm.None;
        if(style>=10)ArtifactFlight();
        else if(myth)Legend();
        else if(style>=0)WeaponFlight();
        else{
            var tail=head-V.Right*Min(26,dist);
            bool fire=blow.Move is "火球术" or "火球符" or "火球符·注灵" or "焚天火雨";
            bool ice=blow.Move=="冰锥术";
            Brush(tail,tail.Lerp(head,.45f),head,fire?3.7f:1.91f,ink.Body,.9f,.64f);
            Brush(tail,tail.Lerp(head,.36f),head,1.13f,ink.Light,.91f,.72f);
            Glow(head,new(10,10),ink.Body,.84f);
            if(ice){
                for(int i=-1;i<=1;i++){
                    V p=head+new V(-Abs(i)*5-2,i*3);
                    Shard(p,V.Right,6.46f,1.68f,ink.Body,.94f);
                    Shard(p,V.Right,5.92f,.64f,ink.Edge,.94f);
                }
            }else if(fire){
                Disc(head,new(4.3f,3.84f),ink.Body,.97f);
                Glow(head,new(4.2f,4.2f),ink.Edge,1);
                for(int i=-1;i<=1;i+=2){
                    V p=tail.Lerp(head,.42f);
                    Brush(p,p+new V(2,6*i),head,1.14f,ink.Light,.9f);
                }
            }else Flare(head,4.26f,.97f);
        }
        if(!small)Wake();
        // The art is authored along +X. Rotate all its local geometry to
        // the simulated bearing, including vertical and over-the-shoulder shots.
        var axis=Unit(d);var side=Across(axis)*(axis.X<0?-1:1);
        for(int i=0;i<vertices;i++)points[i]=from+(axis*points[i].X+side*points[i].Y)*z;
    }
    internal void Descend(V aim,float z,Color hue,float progress,string move){
        MapPass(aim,z,hue);
        bool storm=move is "落雷术" or "落雷符" or "落雷符·注灵";
        float drop=40*(1-progress);
        if(Formula.Relics.TryGetValue(move,out var design)&&Formula.All[(int)design].Form==RelicForm.Stamp){
            Seal(new V(0,-drop-6),8+4*progress,.95f);return;
        }
        for(int i=-1;i<=1;i++){
            V p=new V(i*7,-drop-3);
            V start=p-new V(storm?0:-4,13+Abs(i)*4);
            Brush(start,start.Lerp(p,.45f),p,1.53f,hue,.75f);
            Shard(p,Unit(p-start),3.7f,.94f,ink.Light,.88f);
        }
    }
    internal void FieldContact(V foot,float size,V direction,ExchangeBlow blow,Color hue,float age){
        MapPass(foot,size,hue);
        after=age;end=V.Up*18;
        if(blow.Escaped||blow.Loss<=0||blow.Guard.Length>0){
            Impact(blow,!blow.Escaped,blow.Escaped,direction);
            return;
        }
        var dir=direction.LengthSquared()<1?V.Up:Unit(direction);
        float a=1-Ramp(age,.14f,.84f);
        Glow(end,new V(11,8),ink.Body,a);
        ContactCut(end,dir,7.2f,age,a);
        Splinters(end,dir.Angle(),Out(age),a,10,1.84f);
    }
    internal void Contact(V ground,float z,bool east,int action,Pattern? weapon,SkillCast s,Color hue,float age,float radius,bool separate=false){
        bool melee=s.Kind==CastKind.Melee;
        var dir=new V((float)(s.X-(melee?s.PrevX:s.FromX)),(float)(s.Y-(melee?s.PrevY:s.FromY)));
        if(s.Miss){
            Skid(ground,z,dir,age,radius,s.Kind==CastKind.Ground||action is 4 or 5);
            return;
        }
        MapPass(ground,z,hue);
        float a=1-age;
        float r=Max(3,radius/z);
        var center=V.Zero;
        if(s.Blow.Move is "落雷术" or "落雷符" or "落雷符·注灵"){
            V p=new V(0,-48);
            for(int i=1;i<=6;i++){
                V q=i==6?center:new V((i%2==0?3:-4),-48+8*i);
                Line(p,q,2.1f,ink.Body,a);
                Line(p,q,.83f,ink.Edge,a);
                p=q;
            }
        }
        bool sculpted=s.RelicId!=0&&Formula.Relics.TryGetValue(s.Blow.Move,out var relicKind)&&ForgeLaw.Is(relicKind);
        if(!sculpted&&(s.Kind==CastKind.Ground||s.Blow.Move=="震地")){
            float ring=r*(.62f+.38f*Out(age));
            if(separate){
                Arc(center,r,r*.6f,0,Tau,1.7f,Coal,.65f*a);
                Arc(center,r,r*.6f,0,Tau,.84f,ink.Light,a);
                Disc(center,new V(r,r*.6f),ink.Body,.18f*a);
            }
            Arc(center,ring,ring*.6f,0,Tau,1.42f,ink.Light,a);
            for(int i=0;i<9;i++){
                V u=Dir(Tau*i/9);
                V p=u*new V(ring,ring*.6f)-V.Down*Sin(age*PI)*(3+i%3);
                Shard(p,u,1.59f,.64f,ink.Body,a);
            }
        }
        if(separate)return;
        if(s.Intercepted&&s.Kind==CastKind.Bolt){
            // A short crescent on the upstream side, never a continuation
            // of the shaft beyond the person who took the hit.
            V d=Unit(dir),n=Across(d),p=V.Up*19-d*Out(age)*2;
            float span=7+6*Out(age);
            Stroke(p+n*span+d*5,p-d*8,p-n*span+d*5,2.8f,Coal,.67f*a,Smoke);
            Brush(p+n*span+d*5,p-d*8,p-n*span+d*5,1.65f,Gold,a);
            Brush(p+n*span+d*4,p-d*8,p-n*span+d*4,.7f,Pearl,a);
            for(int i=-1;i<=1;i+=2){
                V side=Unit(n*i-d);
                Spark(p+side*(5+10*Out(age)),side,3*(1-age),1,Gold,a);
            }
        }
        MapWeapon(action,weapon);
        scale.X=east?z:-z;
        after=age;flight=1;beat=10+5*age;
        end=new(0,-19);
        if(s.Blow.Loss>0&&s.Blow.Move is "火球符" or "火球符·注灵" or "火球术"){
            float flare=Out(age);
            Glow(end,new V(15,12),ink.Body,.96f*a);
            for(int i=0;i<8;i++){
                V u=Dir(i*Tau/8+.37f),q=end+u*(3+(6+i%3*2)*flare)-V.Down*(3*age);
                Brush(end+u*2,q+Across(u)*2,q,2.4f*a,ink.Body,.96f*a);
                Shard(q,u,2.3f*a,.8f,ink.Light,a);
            }
        }
        if(s.Blow.Move.StartsWith("唤狼",StringComparison.Ordinal)){
            for(int i=-1;i<=1;i++){
                var p=end+V.Right*(3*i);
                Brush(p+new V(-4,-6),p,p+new V(4,7),1.04f,ink.Edge,a);
            }
        }
        V bearing=s.Kind==CastKind.Ground?V.Down:new V(east?dir.X:-dir.X,dir.Y);
        Impact(s.Blow,!s.Blow.Escaped&&s.Blow.Loss<=0,s.Blow.Escaped,bearing);
    }
}
