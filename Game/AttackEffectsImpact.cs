using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using static System.MathF;

namespace WenXian.Game;

internal sealed partial class AttackEffects {
    void Impact(ExchangeBlow blow,bool block,bool escape,V? incoming=null){
        float spread=Out(after);
        float density=HasSockets?0:crowd;
        float bright=1-Ramp(after,0,.32f),fade=1-Ramp(after,.12f,1-.26f*density);
        float a=(1-Ramp(after,.08f,.75f-.27f*density))*(1-.22f*density);
        if(blow.Guard.Length>0){
            int sep=blow.Guard.IndexOf('、');
            if(Formula.Relics.TryGetValue(sep<0?blow.Guard:blow.Guard[..sep],out var ward)&&ForgeLaw.Is(ward)){
                if(ward!=Design.StarVeil||HasSockets)WardShape(ward,end,after,fade);
                Glint(end,Dir(-1.1f),5,Pearl,a);
                return;
            }
        }
        if(escape){
            for(int i=0;i<(small?4:11);i++){
                V p=end+new V(3+10*R(i),-5+17*spread+R(i+9)*6);
                V d=Dir(-.91f-.89f*R(i+81));
                Stamp(p,d,9,3.6f,ink.Body,a*.45f,Dust);
                Stroke(p+d*(7+R(i+44)*6),p+V.Left*4,p-V.Up*4,1.4f,ink.Light,a*.79f,Dry);
            }
            return;
        }
        if(block||blow.Guard.Length!=0){
            float ward=block?a:a*.51f;
            int cut=blow.Guard.IndexOf('、');
            if(Formula.Relics.TryGetValue(cut<0?blow.Guard:blow.Guard[..cut],out var design)){
                switch(Formula.All[(int)design].Form){
                    case RelicForm.Dome:
                        for(int i=0;i<24;i++)Line(end+Dir(i*PI/12)*14,end+Dir((i+1)*PI/12)*14,1.3f,Gold,ward);
                        break;
                    case RelicForm.Jade:
                        Shard(end,V.Up,8,5,new Color("55eec5"),ward);Glint(end,V.Up,6,Pearl,ward);break;
                    case RelicForm.Charm:Seal(end,6,ward);break;
                    case RelicForm.Shield:Shard(end,V.Up,12,6,Gold,ward);Shard(end,V.Up,10,4,ink.Shade,ward);break;
                }
            }
            // Deflection curves away from the protected torso; no hit on the far side.
            V p=end+new V(5,-9-3*spread),b=end-new V(5+6*spread,0),q=end+new V(4,10+3*spread);
            Stroke(p,b,q,3.4f,ink.Body,ward*.86f,Smoke);
            Stroke(p,b,q,1.74f,ink.Light,ward,Dry);
            Brush(p,b-V.Right,q,.65f,Pearl,ward);
            Glint(end,Dir(-1.35f),4.8f,Gold,ward);
            if(block){
                Splinters(end,PI,spread,fade,13,1.53f);
                return;
            }
        }
        float force=.79f+Sat((float)blow.Loss*3)*.38f;
        float size=(myth?13:10)*swell*force*(1-.23f*density);
        // end is chest height relative to the footprint during a live hit.
        // Use the attack bearing for a thrust or bolt and the weapon cut for a sweep.
        float slant=style switch {1=>.88f,3=>-1.05f,4=>1.25f,5=>-1.28f,6=>-.62f,9=>.54f,_=>Unit(incoming??end).Angle()};
        V axis=Dir(slant),normal=Across(axis);
        if(style is 4 or 5 or 12){
            var floor=end+new V(0,17.9f);
            Ground(floor-V.Right*(7+10*spread),floor+V.Right*(4+11*spread),spread,fade,style==12?.76f:1.13f);
        }
        if(myth)Echo(spread,fade);
        if(a>0){
            // The shortest, brightest accent only lives at contact. The follow
            // through splits in the direction of the actual blade or thrust.
            V p=end-axis*(size*(.79f-.56f*spread));
            V q=end+axis*(size*(.47f+.94f*spread));
            V b=end+normal*(style is 1 or 3?3:0);
            Stamp(end,axis,size*1.3f,size*.93f,ink.Body,bright,Haze);
            Stamp(end,axis,size,size*.69f,ink.Light,bright,Haze);
            float strength=style==10?.53f:1;
            ContactCut(end,axis,size*strength,after,a);
            Stroke(p,b,q,4.4f*strength,ink.Shade,.85f*a,Smoke,.3f);
            Stroke(p,b,q,2.4f*strength,ink.Light,a,Dry,.16f);
            Brush(p-axis*4,b,q+axis*4,1.31f*strength,ink.Edge,a);
            Glint(end,axis,5*strength,ink.Light,bright);
            if(style==11||style==8&&myth){
                for(int i=0;i<(small?3:9);i++){
                    var s=end+new V(R(i)*10-5,3-14*spread*R(i+66));
                    Stamp(s,Dir(-1.73f),5,2.7f,i%3==0?ink.Body:ink.Light,a*.7f,Dust);
                }
            }
        }
        Splinters(end,slant,spread,fade,style==10?7:myth?29:15+rank*2,2.28f);
    }
    void Splinters(V p,float slant,float q,float a,int n,float cone){
        if(small)n=Math.Min(n,7);
        if(!HasSockets)n=(int)(n*(1-.56f*crowd));
        for(int i=0;i<n;i++){
            int k=i*13+style*356;
            V d=Dir(slant+(R(k)-.5f)*cone*2);
            float speed=3.6f+R(k+7)*14;
            V pos=p+d*((.18f+q)*speed*swell)+new V(0,after*after*(5+R(k+2)*6));
            float size=R(k+3);
            float alpha=a*(.6f+.4f*size);
            if(i%4==0)Stamp(pos,d,1.62f*size+.35f,.54f,Soot,alpha*.81f,Fleck);
            else{
                float l=(.52f+size*size*4.1f)*(1-.81f*q);
                Spark(pos,d,l,.22f+.36f*R(k+6),i%3==0?Gold:ink.Light,alpha);
                if(!small&&size>.6f)Glow(pos,new(2.7f,2.7f),i%3==0?Gold:ink.Light,alpha*.76f);
            }
        }
    }
    // The ground is foreshortened. Each chip gets a separate shadow and
    // ballistic rise/fall; the slower, wider component is a rolling dust cloud.
    void Ground(V p,V q,float t,float a,float strength){
        var mid=p.Lerp(q,.5f);
        float len=p.DistanceTo(q);
        Stamp(mid,V.Right,len*.77f,4,Soot,.71f*a,Haze);
        Stroke(p,mid+V.Down*3,q,1.7f,ink.Shade,.82f*a,Dry);
        Stroke(p,mid-V.Down*2,q,1.12f,Sand,a,Dry);
        int count=small?6:!HasSockets&&crowd>.52f?10:22;
        for(int i=0;i<count;i++){
            int k=i*73;
            float age=Sat((t-.17f*R(k))/.83f);
            V foot=p.Lerp(q,R(k+34))+new V(0,3*R(k+3)-1);
            float size=(.55f+R(k+4)*1.22f)*strength;
            if(i%3==0){
                Stamp(foot-V.Down*2.1f,Dir(-.41f*R(k+6)),8*size,4*size,i%2==0?Sand:ink.Shade,.68f*a,Dust);
                continue;
            }
            V rock=foot-V.Down*((2+R(k+1)*8)*4*age*(1-age)*strength);
            V d=Dir(i+age*6);
            float s=.15f*size*size+.16f;
            Stamp(foot,V.Right,2*s,s,Soot,a*.87f,Haze);
            Stamp(rock,d,s*1.49f,s,Soot,a*.95f,Fleck);
            Stamp(rock-V.Down*s*.55f,d,s*.88f,s*.54f,Sand,a*.73f,Fleck);
        }
    }
}
