using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Yuetuan
{
    internal sealed partial class PanelWindow
    {
        GameMode gameMode;
        Action gameStart;
        bool gamePage;
        internal void BindGame(GameMode mode,Action start)
        {
            gameMode=mode;gameStart=start;UpdateGame();
        }
        void InitGamePage()
        {
            Get<ToggleButton>("GameTab").Click+=(o,e)=>Page(false,false,true);
            Get<ToggleButton>("GameStart").Click+=(o,e)=>{
                Get<ToggleButton>("GameStart").IsChecked=true;
                if(gameStart!=null)gameStart();
                UpdateGame();
            };
        }
        internal void UpdateGame()
        {
            if(gameMode==null||!gamePage)return;
            bool on=gameMode.Enabled,busy=gameMode.Busy;
            var button=Get<ToggleButton>("GameStart");
            button.IsChecked=true;
            button.IsEnabled=!busy&&!on;
            button.Opacity=busy?.65:1;
            Get<TextBlock>("GameAction").Text=on?"游戏模式已开启":busy?"等待启动":"开启游戏模式";
            Get<TextBlock>("GameIcon").Text=on?"\uE73E":"\uEA18";
            Get<TextBlock>("GameState").Text=gameMode.Info;
            Get<System.Windows.Shapes.Ellipse>("GameDot").Fill=on?PaintBrush(Draw.Rgb(0x27AD84)):(busy?Brushes.DarkOrange:muted);
            Get<TextBlock>("GameLevel").Text=on?"管理员权限":"普通权限";
        }
    }
}
