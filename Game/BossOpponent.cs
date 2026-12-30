using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    bool DrawBossOpponent(Actor a,V foot,float size){
        if(a.Child||a.Encounter!=null||a.BusyField||a.Passenger||a.AirStep>=0||zoom<.43f)return false;
        var f=world.WildCombat.GetValueOrDefault(a.Id);
        double now=WildTime;
        bool hit=f!=null&&f.Struck+4.8>now,evade=f!=null&&f.Evade>now;
        if(!hit&&!evade&&a.Leg is {CoverBeast:>0} leg&&
           world.BeastById(leg.CoverBeast) is {Dead:<0} quarry&&quarry.Map==current){
            int age=MapWardrobe.Stage(a.Age(world.Tick),a.AppearanceShare(world.Tick)>=.7);
            if(age<2)return false;
            // Keep the same leading foot through a short backward step.
            var direction=new V((float)(a.ToX-a.FromX),(float)(a.ToY-a.FromY)*2);
            if(leg.Backstep)direction=-direction;
            float angle=FaceActor(a,Mathf.Atan2(direction.X,-direction.Y));
            if(a.Devil)batch.Draw(art.Glow,foot-new V(0,14*size),size,new Color("b61b23a8"));
            ArmedStride(a,foot,size,age,angle,true);
            rendered.Add((foot,a.Id,false));return true;
        }
        var b=world.WildThreat(a);
        // A stationary archer between shots should face the quarry rather
        // than using the party's picnic or waiting pose.
        bool ready=!a.Moving&&a.Party is {Kind:OutingKind.Mountain}&&f!=null&&f.NextAttack>=now;
        if(hit||evade||ready||f!=null&&f.AttackAt+6>now){
            int id=hit?f!.Impactor:f!.LastTarget;
            if(hit||b==null)b=world.BeastById(id);
        }
        if(b==null||b.Map!=current||!b.Boss&&!hit&&!evade&&!(ready&&b.Dead<0&&b.Target>0))return false;
        int stage=MapWardrobe.Stage(a.Age(world.Tick),a.AppearanceShare(world.Tick)>=.7);
        if(stage<2)return false;
        var delta=BeastFoot(b)-foot;
        var look=world.OutfitOf(a);var weapon=a.Wearing(BodySlot.Weapon);
        var stride=a.Step is {} s?new V((float)(s.NextX-s.X),(float)(s.NextY-s.Y)*2):V.Zero;
        bool walking=stride.LengthSquared()>.001f;
        var facing=new V(delta.X,2*delta.Y);
        var heading=walking&&!hit&&!evade?stride:facing;
        float yaw=FaceActor(a,Mathf.Atan2(heading.X,-heading.Y));
        if(walking&&!hit&&!evade&&a.Leg is {Style:Gait.Run}&&world.RangedHunter(a)){
            if(a.Devil)batch.Draw(art.Glow,foot-new V(0,14*size),size,new Color("b61b23a8"));
            if(a.Fatigue<1)RunDust(a,foot,size,stride.Normalized(),false);
            ArmedStride(a,foot,size,stage,yaw,true);
            rendered.Add((foot,a.Id,false));return true;
        }
        var pose=AirPose.Track(236,8,now*.69+a.Id);
        V shown=foot;
        if(hit){
            float t=(float)(now-f!.Struck)/4.8f,peak=Mathf.Sin(t*Mathf.Pi);
            pose=AirPose.Track(256,12,11*t,false);
            shown-=V.Down*(float)(Math.Min(9,Math.Abs(f.PushX)*.22+Math.Abs(f.PushY)*.42)*size*peak);
            if(t<.58f)batch.Draw(art.Glow,shown-V.Down*(14*size),size*(1.25f-t),new Color(1,.32f,.08f,(.58f-t)*1.4f));
        }else if(evade){
            float t=Math.Clamp(1-(float)(f!.Evade-now)/6,0,1),spring=Mathf.Sin(Mathf.Pi*t);
            V slide=(walking?stride.Normalized():facing.Normalized().Orthogonal())*new V(1,.5f);
            shown+=slide*size*(walking?5:10)*spring-V.Down*(size*10*spring);
            pose=AirPose.Gait(stage,true,a.Id,now*.28);
            batch.Draw(art.Glow,shown-slide*10*size-V.Down*size*12,size*(.5f+spring),new Color(.4f,1,.9f,spring*.65f));
        }else if(walking){
            pose=AirPose.Gait(stage,true,a.Id,now*.145);
            RunDust(a,foot,size,stride.Normalized(),false);
        }
        if(a.Devil)batch.Draw(art.Glow,shown-new V(0,14*size),size,new Color("b61b23a8"));
        if(weapon!=null&&(hit||evade)){
            int mode=hit?2:evade?1:-1;
            float key=hit?7*(float)((now-f!.Struck)/4.8):evade?7*(1-(float)(f!.Evade-now)/6):0;
            batch.Flush();
            Sky.Arm(look,stage,weapon.Info.Style,weapon.Info,shown,size,delta.X>=0,yaw,a.Devil,
                0,0,mode,key);
            Sky.Submit(batch);
        }else DrawLand(look,stage,shown,size,yaw,pose,a.Devil,weapon,Grouped(a));
        rendered.Add((foot,a.Id,false));return true;
    }
}
