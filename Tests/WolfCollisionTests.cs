namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckWolfCollision(Rules rules,Action<bool,string> check){
        const int mid=48*96+48;
        foreach(var obstacle in new[]{Ground.Wood,Ground.Peak,Ground.Grass}){
            var w=global::WorldCollisionTests.Field(rules,obstacle);
            var map=w.Maps[0];
            var (x,y)=map.Point(mid);
            if(obstacle==Ground.Wood){
                check(w.Trees(0).TryGet(mid,out var tree),"林地有真实树干");
                (x,y)=(tree.X,tree.Y);
            }
            if(obstacle==Ground.Grass)w.Houses(0)!.Add(map,new HouseBase(x,y,40,29,23),mid);
            var keeper=w.SpawnAt(0,mid-4);
            foreach(var pet in new WolfFoot[]{new(),new DivineWolfFoot()}){
                double start=x-108,end=x+108;
                check(!w.WolfTerrain(0,start,y,end,y,pet.Radius),$"{obstacle} 拦下半径 {pet.Radius} 的整段移动");
                pet.X=pet.PrevX=start;pet.Y=pet.PrevY=y;pet.Placed=true;
                double sidestep=0;
                for(int i=0;i<45&&pet.X<end-2;i++){
                    w.WalkWolf(0,keeper,pet,end,y,12,1);
                    sidestep=Math.Max(sidestep,Math.Abs(pet.Y-y));
                    if(!pet.Placed||!w.WolfTerrain(0,pet.PrevX,pet.PrevY,pet.X,pet.Y,pet.Radius))
                        throw new Exception($"{obstacle} 的绕行提交了穿模落脚");
                }
                check(pet.X>=end-2&&sidestep>pet.Radius*.48,
                    $"半径 {pet.Radius} 绕过 {obstacle}，行程 {pet.X-start:F1}/{end-start:F1}，侧移 {sidestep:F1}");
            }
        }
        {
            var w=global::WorldCollisionTests.Field(rules);
            var (x,y)=w.Maps[0].Point(mid);
            var keeper=w.SpawnAt(0,mid-4);var other=w.SpawnAt(0,mid);
            var a=new WolfFoot();var b=new WolfFoot();
            check(w.PlaceWolf(0,keeper,a,x-57,y,0)&&w.PlaceWolf(0,keeper,b,x-57,y,0)&&
                WolfDistance(a.X-b.X,a.Y-b.Y)>a.Radius+b.Radius,"同一落点附近连召两狼，各自寻找无重叠的位置");
            check(!w.WolfClearActors(0,x-30,y,x+30,y,a.Radius)&&
                !w.ClearOfWolves(0,a.X-45,a.Y,a.X+45,a.Y,w.PersonRadius(other)),"狼和修士双向碰撞，两个净空端点也不能穿过去");
            check(SolidSweeps(-48,0,48,0,0,-48,0,48,16)&&
                !SolidSweeps(-48,0,48,0,-48,11,48,11,16),"移动段中央相撞会被挡下，相邻净空通道可以通行");
            var saved=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(w)==Storage.Hash(saved),"碰撞索引不进入存档");
        }
    }
}
