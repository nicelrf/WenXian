using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Resolve the recorded move, never just the owner's loadout. A school
    // technique can take precedence even with a legendary weapon equipped.
    static readonly Dictionary<string,Pattern> attackPatterns=Armory.All
        .Where(p=>p.Slot==BodySlot.Weapon).ToDictionary(p=>p.Name,StringComparer.Ordinal);
    static string MoveBase(string move)=>move.EndsWith("·注灵",StringComparison.Ordinal)?move[..^3]:move;
    static int WeaponAction(ExchangeBlow blow,out Pattern? weapon){
        var name=MoveBase(blow.Move);
        if(attackPatterns.TryGetValue(name,out weapon))return weapon.Style;
        return Formula.Relics.TryGetValue(name,out var design)?Formula.All[(int)design].Form switch{
            RelicForm.Pin or RelicForm.Shuttle=>10,RelicForm.Mirror or RelicForm.Stamp=>11,_=>-1}:-1;
    }
    static int GripFrame(float phase){
        // Logical keys remain selectable even as their playback speeds vary.
        return Math.Clamp((int)(phase*15+.00001f),0,15);
    }
    static readonly Design[] ArtifactMoves=[Design.Needle,Design.Mirror];

    bool DrawArmedPose(Attire look,int stage,V foot,float size,bool east,bool devil,bool focus,
        int action,Pattern? weapon,float phase,V? target,ExchangeBlow? strike,bool effects=true,float? yaw=null,Wearable? carried=null){
        if(stage>=2&&(weapon!=null&&action is >=0 and <10||action is >=10 and <=13)){
            batch.Flush();
            var path=Sky.Arm(look,stage,action,weapon,foot,size,east,yaw,devil,phase,PracticeAngle,carried:carried);
            Sky.Submit(batch);
            if(weapon==null&&action is 10 or 11&&target is {} endPoint&&strike!=null)
                DrawArtifactEffects(Formula.Relics.GetValueOrDefault(MoveBase(strike.Move),ArtifactMoves[action-10]),path.Grip,path.Launch,endPoint,east,phase,size,strike,effects);
            if(weapon!=null&&(effects||action==Armory.Bow&&phase>=7f/15)&&target is {} aim&&strike!=null){
                var fx=attackEffects??=new();
                fx.BladePath=path;
                try{DrawAttackEffects(weapon,path.Grip,path.Tip,path.Launch,aim,east,phase,size,strike,effects);}
                finally{fx.BladePath=null;}
            }
            return true;
        }
        return false;
    }
    // The gallery still plays the full choreography. In the field, draw
    // only the body and what is in its hands. Flight has its own clock.
    bool PaintExchange(Actor a,SkillCast s,float phase,int stage,Fighter post,float size,double? huntTime=null){
        int action=WeaponAction(s.Blow,out var weapon);
        if(action<0&&a.Path==Discipline.Spirit&&World.HasStaff(a)&&s.Blow.Move.StartsWith("唤狼",StringComparison.Ordinal)){
            weapon=a.Wearing(BodySlot.Weapon)!.Info;action=Armory.Staff;
        }
        bool gesture=action<0&&(a.Path==Discipline.Spell||huntTime.HasValue&&s.Kind!=CastKind.Melee);
        if(action<0&&!gesture)return false;
        double now=huntTime??CombatTime;
        bool winding=now<s.Release;
        V? aim=winding?Screen(s.AimX,s.AimY)-new V(0,19*size):null;
        float yaw=(float)Math.Atan2(s.AimX-s.FromX,(s.FromY-s.AimY)/.6);
        if(gesture){
            bool grouped=Grouped(a)&&zoom<=.58f;
            if(!grouped)batch.Flush();
            var look=world.OutfitOf(a);
            V main,other;
            if(s.SpellForm>0)
                (main,other)=Sky.CastSpell(look,stage,s.SpellForm,post.Foot,size,yaw,a.Devil,phase,
                    grouped?batch:null,grouped?1:0);
            else{
                // Talismans retain the short, generic hand motion.
                var trace=Sky.Arm(look,stage,9,null,post.Foot,size,post.East,yaw,a.Devil,phase,0,
                    instances:grouped?batch:null,lod:grouped?1:0);
                main=trace.Grip;other=trace.Tip;
            }
            if(!grouped){
                Sky.Submit(batch);
                if(winding){
                    var hue=new Color(CastHue(s,post.Red),.87f);
                    batch.Draw(art.Glow,main,size*(.19f+phase),hue);
                    batch.Draw(art.Glow,other,size*.21f,hue);
                    if(zoom>1.1f){
                        batch.Flush();
                        var glyph=attackEffects??=new();
                        glyph.HandSeal(main,size,phase,hue);glyph.Submit(GetCanvasItem());
                    }
                }
            }
            return true;
        }
        if(weapon!=null)phase=WeaponBeat(action,s,now);
        if(weapon!=null&&Grouped(a)&&zoom<=.58f){
            Sky.Arm(world.OutfitOf(a),stage,action,weapon,post.Foot,size,post.East,yaw,a.Devil,phase,0,
                instances:batch,lod:agents.Count>=1200?1:2);
            return true;
        }
        return DrawArmedPose(world.OutfitOf(a),stage,post.Foot,size,post.East,a.Devil,a.Id==selected,
            action,weapon,phase,s.Blow.Move.StartsWith("唤狼",StringComparison.Ordinal)?null:aim,s.Blow,zoom>.58f,yaw,a.Wearing(BodySlot.Weapon));
    }
}
