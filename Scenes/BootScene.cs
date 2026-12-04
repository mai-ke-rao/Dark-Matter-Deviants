using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DMD.Audio;
using DMD.Core;
using DMD.UI;

namespace DMD.Scenes
{
    /// <summary>
    /// First screen: loads every sprite, builds corruption variants and synthesises all music and sound on a worker
    /// thread. The loading bar reflects real work; a short minimum keeps the logo on screen long enough to breathe.
    /// </summary>
    public sealed class BootScene : Scene
    {
        float _t;
        bool _left;
        static readonly string[] Lines =
        {
            "UNSEALING THE GATE", "CARVING THE PIXELS", "TUNING THE VOID CHOIR", "WAKING THE DEVIANTS", "LISTENING TO THE ABYSS",
        };

        public override void Update(float dt)
        {
            _t += dt;
            Assets.Step(24);
            if (!_left && Assets.Done && AudioManager.Ready && _t > 2.6f)
            {
                _left = true;
                G.Goto(new MainMenuScene(), 0.6f);
            }
        }

        float Progress => Assets.Progress * 0.35f + AudioManager.Progress * 0.65f;

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            Gfx.Rect(0, 0, 640, 360, Pal.Void0);
            // perspective floor grid fading into nothing
            for (int i = 0; i < 14; i++)
            {
                float k = i / 14f;
                int y = 230 + (int)(k * k * 130);
                Gfx.Rect(0, y, 640, 1, Pal.Void3 * (0.3f + k));
            }
            for (int i = -12; i <= 12; i++)
                Gfx.Line(new Vector2(320 + i * 6, 230), new Vector2(320 + i * 60, 360), Pal.Void3 * 0.8f);
            if (Assets.Has("chars/20_logo_full"))
            {
                var logo = Assets.Get("chars/20_logo_full");
                float a = MathF.Min(1, _t * 1.5f);
                sb.Draw(logo, new Vector2(320 - logo.Width, 70), null, Color.White * a, 0, Vector2.Zero, 2, SpriteEffects.None, 0);
            }
            else Gfx.TextC("DARK MATTER DEVIANTS", 320, 100, Pal.Bronze4, 3);

            if (Assets.Has("chars/22_spinner_strip_8f_28px")) Ui.Spinner(new Vector2(205, 251), _t);
            Ui.ProgressBar(new Rectangle(225, 245, 200, 12), Progress, _t);
            Gfx.Tiny(Lines[(int)(_t / 0.9f) % Lines.Length], 225, 262, Pal.Bone0);
            Gfx.TinyR($"{(int)(Progress * 100)}%", 425, 262, Pal.DmText);
            Gfx.Tiny("V1.0", 6, 350, Pal.Iron2);
            sb.End();
        }
    }
}
