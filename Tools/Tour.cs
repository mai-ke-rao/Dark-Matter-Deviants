using System;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;
using DMD.Scenes;
using DMD.Sim;

namespace DMD.Tools
{
    /// <summary>
    /// Scripted walk through every screen that saves screenshots, used to check visuals without a human at the keyboard.
    /// Enabled with the environment variable DMD_TOUR=1.
    /// </summary>
    public static class Tour
    {
        static float _t;
        static int _step;

        public static void Run(GameRoot g, float dt)
        {
            _t += dt;
            float[] times = { 4.5f, 5f, 6.5f, 7f, 8.2f, 11f, 11.5f, 30f, 31f, 32f, 33f, 34f, 35f, 36f, 37f, 38f, 39f, 43f, 44f, 70f, 85f, 86f };
            if (_step >= times.Length || _t < times[_step]) return;
            var gp = g.Current as GameplayScene;
            switch (_step)
            {
                case 0: g.Screenshot("01_menu"); break;
                case 1: g.Goto(new HeroSelectScene()); break;
                case 2: g.Screenshot("02_heroselect"); break;
                case 3: g.Goto(new LoadingScene(() => new World(4242, 2, 1), 2)); break;
                case 4: g.Screenshot("03_loading"); break;
                case 5: g.Screenshot("04_prep"); break;
                case 6: gp?.DebugAutoBuild(); gp?.DebugStart(3); break;
                case 7: g.Screenshot("05_wave"); break;
                case 8: gp?.DebugUpgrades(); break;
                case 9: g.Screenshot("06_upgrades"); break;
                case 10: gp?.DebugUpgrades(); gp?.DebugCast(); break;
                case 11: g.Screenshot("07_spell"); break;
                case 12: g.Goto(new CodexScene()); break;
                case 13: g.Screenshot("08_codex"); g.Goto(new OptionsScene(() => new MainMenuScene())); break;
                case 14: g.Screenshot("09_options"); break;
                case 15: g.Goto(new LoadingScene(() => { var w = new World(777, 0, 1); w.DebugJump(10, 4); w.Relic = 2; return w; }, 0)); break;
                case 16: break;
                case 17: gp?.DebugAutoBuild(); gp?.DebugAutoBuild(); gp?.DebugStart(2); break;
                case 18: break;
                case 19: g.Screenshot("10_boss"); break;
                case 20: g.Screenshot("11_boss_late"); break;
                case 21: g.Exit(); break;
            }
            _step++;
        }
    }
}
