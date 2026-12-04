using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace DMD.Core
{
    /// <summary>Per-frame keyboard / mouse snapshot. Mouse is reported in virtual (640x360) coordinates.</summary>
    public static class Input
    {
        private static KeyboardState _k, _pk;
        private static MouseState _m, _pm;
        public static Point Mouse;
        public static bool MouseInside;
        /// <summary>Set by UI when a click was consumed, so the world underneath does not react.</summary>
        public static bool ClickConsumed;
        public static int WheelDelta;
        public static bool WindowActive = true;

        public static void Update(Matrix screenToVirtual, Rectangle viewport, bool active)
        {
            WindowActive = active;
            _pk = _k; _pm = _m;
            _k = Keyboard.GetState();
            _m = Microsoft.Xna.Framework.Input.Mouse.GetState();
            var v = Vector2.Transform(new Vector2(_m.X, _m.Y), screenToVirtual);
            Mouse = new Point((int)System.MathF.Floor(v.X), (int)System.MathF.Floor(v.Y));
            MouseInside = viewport.Contains(_m.X, _m.Y);
            WheelDelta = _m.ScrollWheelValue - _pm.ScrollWheelValue;
            ClickConsumed = false;
            if (!active) { _pk = _k; _pm = _m; }
        }

        public static bool Down(Keys k) => _k.IsKeyDown(k);
        public static bool Pressed(Keys k) => _k.IsKeyDown(k) && !_pk.IsKeyDown(k);
        public static bool Released(Keys k) => !_k.IsKeyDown(k) && _pk.IsKeyDown(k);

        public static bool LeftDown => _m.LeftButton == ButtonState.Pressed;
        public static bool LeftPressed => _m.LeftButton == ButtonState.Pressed && _pm.LeftButton == ButtonState.Released;
        public static bool LeftReleased => _m.LeftButton == ButtonState.Released && _pm.LeftButton == ButtonState.Pressed;
        public static bool RightPressed => _m.RightButton == ButtonState.Pressed && _pm.RightButton == ButtonState.Released;

        public static bool Click => LeftPressed && !ClickConsumed;
        public static bool Hover(Rectangle r) => r.Contains(Mouse);
        /// <summary>Returns true if the rect was clicked this frame and consumes the click.</summary>
        public static bool Clicked(Rectangle r)
        {
            if (LeftPressed && !ClickConsumed && r.Contains(Mouse)) { ClickConsumed = true; return true; }
            return false;
        }
        public static void Consume() => ClickConsumed = true;

        public static bool Confirm => Pressed(Keys.Enter) || Pressed(Keys.Space);
        public static bool Back => Pressed(Keys.Escape);
        public static bool Up => Pressed(Keys.Up) || Pressed(Keys.W);
        public static bool DownKey => Pressed(Keys.Down) || Pressed(Keys.S);
        public static bool Left => Pressed(Keys.Left) || Pressed(Keys.A);
        public static bool Right => Pressed(Keys.Right) || Pressed(Keys.D);
    }
}
