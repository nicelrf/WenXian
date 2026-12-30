using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    ulong speedProbeStart;

    void SpeedSettingsProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(OS.GetCmdlineUserArgs().Contains("--speed-resume")){
                Expect(speedLimit==20&&SpeedChoiceCount==7&&speed==1,"重启后记住 20 倍上限");
                GD.Print("SPEED RESTORE OK");running=false;GetTree().Quit();return;
            }
            void StartRate(int x){
                Click(x,125);
                pausedAt=world.Tick;speedProbeStart=0;
            }
            bool CheckRate(int rate){
                if(speedProbeStart==0){
                    pausedAt=world.Tick;speedProbeStart=Time.GetTicksUsec();probeStep--;return false;
                }
                double seconds=(Time.GetTicksUsec()-speedProbeStart)/1e6;
                if(seconds<1.1){probeStep--;return false;}
                double measured=(world.Tick-pausedAt)/seconds;
                Expect(speed==rate&&Math.Abs(measured/(World.TickRate*rate)-1)<.25,
                    $"{rate} 倍，实测 {measured:F1} 刻/秒");
                return true;
            }
            switch(++probeStep){
                case 1:Expect(speedLimit==5&&SpeedChoiceCount==5,"默认开放 1 至 5 倍");ClickHome(2);break;
                case 2:Expect(view==Page.Settings&&setup,"主菜单打开普通设置");Click(946,789);break;
                case 3:Expect(speedLimit==10&&speed==1&&!HasChanges(),"启用 10 倍档，当前速度维持一倍");Press(Key.Escape);break;
                case 4:ClickHome(0);break;
                case 5:Expect(view==Page.Create,"正常创世入口");Click(440,90);break;
                case 6:Click(276,167);break;
                case 7:Click(305,758);break;
                case 8:
                    Expect(view==Page.Game&&speed==0&&world.People.Count==0,"现行山野新世界暂停开局");
                    CheckCaptureMap("speed-settings");Click(480,53);break;
                case 9:
                    Expect(rateMenu&&SpeedChoiceCount==6&&InToolStrip(new(560,125))&&!InToolStrip(new(618,125)),"顶栏只开放到 10 倍");
                    StartRate(560);break;
                case 10:if(CheckRate(10))Press(Key.F3);break;
                case 11:Expect(view==Page.Settings&&!setup,"世界内用 F3 打开普通设置");Click(1038,789);break;
                case 12:
                    Expect(speedLimit==20&&speed==10,"开放 20 倍档，维持正在使用的 10 倍");
                    Snapshot("设置");Press(Key.Escape);break;
                case 13:Click(480,53);break;
                case 14:
                    Expect(rateMenu&&SpeedChoiceCount==7&&InToolStrip(new(618,125)),"顶栏开放 10 倍和 20 倍");
                    Snapshot("顶栏倍速");StartRate(618);break;
                case 15:if(CheckRate(20))Press(Key.F3);break;
                case 16:Click(946,789);break;
                case 17:Expect(speed==10&&resume==10,"调低上限后立即回到 10 倍");Press(Key.Escape);break;
                case 18:Press(Key.Space);pausedAt=world.Tick;Press(Key.F3);break;
                case 19:Click(853,789);break;
                case 20:
                    Expect(speed==0&&resume==5&&world.Tick==pausedAt&&SpeedChoiceCount==5,"暂停时调低上限，继续档位降为 5 倍");
                    Click(1038,789);break;
                case 21:Expect(speed==0&&resume==5&&speedLimit==20,"提高上限后保持暂停");Press(Key.Escape);break;
                case 22:savedState=Storage.Hash(world);Press(Key.F5);Press(Key.F9);break;
                case 23:Expect(view==Page.Confirm,"快读确认");Click(918,540);break;
                case 24:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState&&speedLimit==20&&speed==0,"读回当前存档与本机倍速上限");
                    for(int i=0;i<500;i++)world.SpawnOnLand();
                    Select(world.People[0].Id,showProfile:false);break;
                case 25:Click(480,53);break;
                case 26:StartRate(618);break;
                case 27:
                    if(speed==20&&UseTimeline&&world.Tick-pausedAt<8){probeStep--;break;}
                    Expect(speed==20&&UseTimeline,"500 人世界以 20 倍进入后台推演并继续推进");
                    Press(Key.F);break;
                case 28:
                    Expect(world.PossessedId!=0&&speed==1&&resume==1,"从 20 倍附身后固定一倍");
                    Click(480,53);Expect(!rateMenu,"附身时锁定顶栏调速");Press(Key.Key0);
                    Expect(speed==0,"附身暂停");Press(Key.Key0);Expect(speed==1,"附身恢复至一倍");
                    GD.Print("SPEED SETTINGS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SPEED SETTINGS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
