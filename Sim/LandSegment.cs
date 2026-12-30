namespace WenXian.Sim;

public sealed partial class Region {
    // Follow the projected foot, not the possibly different trail joining its
    // endpoints. Trees, buildings and the padded peak outline use GroundClear.
    internal bool LandSegment(double x,double y,double endX,double endY){
        double u=x/64+y/32+Width*.5,v=y/32-x/64+Height*.5;
        double toU=endX/64+endY/32+Width*.5,toV=endY/32-endX/64+Height*.5;
        // Bounds before truncation, including negative fractions and NaNs.
        if(!(u>=0&&u<Width&&v>=0&&v<Height&&toU>=0&&toU<Width&&toV>=0&&toV<Height))return false;
        int col=(int)u,row=(int)v,cell=col+row*Width;
        if(!Land(cell))return false;
        int cols=(int)toU-col,rows=(int)toV-row;
        if((cols|rows)==0)return true;
        if(Math.Abs(cols)+Math.Abs(rows)==1)return Land(cell+cols+rows*Width);

        int sx=Math.Sign(cols),sy=Math.Sign(rows),stepY=sy*Width;
        cols=Math.Abs(cols);rows=Math.Abs(rows);
        double du=Math.Abs(toU-u),dv=Math.Abs(toV-v);
        double nextU=sx>0?col+1-u:u-col,nextV=sy>0?row+1-v:v-row;
        // Compare boundary times by cross multiplication. Near a vertex,
        // require both side cells just like Step(). Each iteration consumes
        // at least one grid edge, even starting exactly on a boundary.
        double epsilon=1e-11*(du+dv);
        while(cols>0&&rows>0){
            double delta=nextU*dv-nextV*du;
            if(delta< -epsilon){cell+=sx;nextU++;cols--;}
            else if(delta>epsilon){cell+=stepY;nextV++;rows--;}
            else {
                if(!Land(cell+sx)||!Land(cell+stepY))return false;
                cell+=sx+stepY;nextU++;nextV++;cols--;rows--;
            }
            if(!Land(cell))return false;
        }
        for(int i=0;i<cols;i++)if(!Land(cell+=sx))return false;
        for(int i=0;i<rows;i++)if(!Land(cell+=stepY))return false;
        return true;
    }
}
