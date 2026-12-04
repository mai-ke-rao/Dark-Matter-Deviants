using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using DMD.Audio;
using DMD.Scenes;

namespace DMD.Core
{
    public abstract class Scene
    {
        public GameRoot G;
        /// <summary>Scenes that sit under a transition still update (e.g. the gameplay world) unless they opt out.</summary>
        public virtual void Enter() { }
        public virtual void Leave() { }
        public abstract void Update(float dt);
        public abstract void Draw(SpriteBatch sb);
    }

    /// <summary>
    /// Owns the window, the 640x360 virtual canvas (16:9) and scene transitions. The canvas is scaled to the window with
    /// integer nearest-neighbour scaling (or fit-to-window) and letterboxed, so pixel art stays razor sharp.
    /// </summary>
    public sealed class GameRoot : Game
    {
        public const int VW = 640, VH = 360;

        public readonly GraphicsDeviceManager Gdm;
        public SpriteBatch SB;
        public Settings Settings;
        public Profile Profile;
        RenderTarget2D _canvas;
        Rectangle _dest;
        Matrix _screenToVirtual = Matrix.Identity;

        Scene _scene, _next;
        float _fade = 1f;     // 1 = black
        bool _fadingOut;
        float _fadeSpeed = 3f;
        public float Shake;
        Vector2 _shakeOff;
        readonly Random _shakeRng = new();

        public Scene Current => _scene;

        public GameRoot()
        {
            Gdm = new GraphicsDeviceManager(this)
            {
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferMultiSampling = false,
            };
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
            Window.Title = "Dark Matter Deviants";
            Content.RootDirectory = "Content";
            IsFixedTimeStep = false;
            Settings = Storage.Load<Settings>("settings.json");
            Profile = Storage.Load<Profile>("profile.json");
            if (Environment.GetEnvironmentVariable("DMD_TOUR") == "1") Tour = DMD.Tools.Tour.Run;
        }

        protected override void Initialize()
        {
            if (Settings.ResolutionIndex < 0)
            {
                var dm = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                Settings.ResolutionIndex = 0;
                for (int i = 0; i < Settings.Resolutions.Length; i++)
                    if (Settings.Resolutions[i].w <= dm.Width * 0.9f && Settings.Resolutions[i].h <= dm.Height * 0.9f) Settings.ResolutionIndex = i;
            }
            ApplyVideo();
            Window.ClientSizeChanged += (_, _) => RecalcDest();
            base.Initialize();
        }

        public void ApplyVideo()
        {
            var dm = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            var (w, h) = Settings.Resolutions[Math.Clamp(Settings.ResolutionIndex, 0, Settings.Resolutions.Length - 1)];
            Gdm.HardwareModeSwitch = false; // borderless fullscreen: instant alt-tab, no mode change
            if (Settings.Fullscreen)
            {
                Gdm.PreferredBackBufferWidth = dm.Width;
                Gdm.PreferredBackBufferHeight = dm.Height;
                Gdm.IsFullScreen = true;
            }
            else
            {
                Gdm.IsFullScreen = false;
                Gdm.PreferredBackBufferWidth = Math.Min(w, dm.Width);
                Gdm.PreferredBackBufferHeight = Math.Min(h, dm.Height);
            }
            Gdm.SynchronizeWithVerticalRetrace = Settings.VSync;
            Gdm.ApplyChanges();
            RecalcDest();
        }

        public void ApplyAudio()
        {
            AudioManager.MasterVolume = Settings.MasterVolume;
            AudioManager.MusicVolume = Settings.MusicVolume;
            AudioManager.SfxVolume = Settings.SfxVolume;
        }

        void RecalcDest()
        {
            var pp = GraphicsDevice?.PresentationParameters;
            if (pp == null) return;
            int bw = pp.BackBufferWidth, bh = pp.BackBufferHeight;
            float scale = MathF.Min(bw / (float)VW, bh / (float)VH);
            if (Settings.PixelPerfect && scale >= 1f) scale = MathF.Floor(scale);
            int w = (int)(VW * scale), h = (int)(VH * scale);
            _dest = new Rectangle((bw - w) / 2, (bh - h) / 2, w, h);
            _screenToVirtual = Matrix.CreateTranslation(-_dest.X, -_dest.Y, 0) * Matrix.CreateScale(VW / (float)w, VH / (float)h, 1);
        }

        protected override void LoadContent()
        {
            SB = new SpriteBatch(GraphicsDevice);
            _canvas = new RenderTarget2D(GraphicsDevice, VW, VH, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            Gfx.Init(GraphicsDevice, SB);
            PixelFont.Build(GraphicsDevice);
            Assets.Begin(GraphicsDevice);
            AudioManager.BeginGenerate();
            ApplyAudio();
            RecalcDest();
            SetScene(new BootScene());
        }

        void SetScene(Scene s)
        {
            _scene?.Leave();
            _scene = s;
            s.G = this;
            s.Enter();
        }

        /// <summary>Fade to black, swap scenes, fade back in.</summary>
        public void Goto(Scene s, float fadeTime = 0.35f)
        {
            if (_next != null) return;
            _next = s;
            _fadingOut = true;
            _fadeSpeed = 1f / MathF.Max(0.05f, fadeTime);
        }

        public bool Transitioning => _next != null || _fade > 0.01f;

        public void AddShake(float amount)
        {
            if (Settings.ScreenShake) Shake = MathF.Min(12f, MathF.Max(Shake, amount));
        }

        protected override void Update(GameTime gameTime)
        {
            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);
            Input.Update(_screenToVirtual, _dest, IsActive);

            if ((Input.Down(Keys.LeftAlt) || Input.Down(Keys.RightAlt)) && Input.Pressed(Keys.Enter) || Input.Pressed(Keys.F11))
            {
                Settings.Fullscreen = !Settings.Fullscreen;
                ApplyVideo();
                Storage.Save("settings.json", Settings);
            }

            AudioManager.Update(dt);

            if (_next != null && _fadingOut)
            {
                _fade += dt * _fadeSpeed;
                if (_fade >= 1f)
                {
                    _fade = 1f;
                    _fadingOut = false;
                    var n = _next;
                    _next = null;
                    SetScene(n);
                }
            }
            else if (_fade > 0) _fade = MathF.Max(0, _fade - dt * _fadeSpeed);

            if (_next != null) Input.Consume(); // no clicks during a fade
            _scene?.Update(dt);

            if (Shake > 0)
            {
                Shake = MathF.Max(0, Shake - dt * 18f);
                _shakeOff = new Vector2((float)(_shakeRng.NextDouble() * 2 - 1), (float)(_shakeRng.NextDouble() * 2 - 1)) * Shake;
            }
            else _shakeOff = Vector2.Zero;

            if (Input.Pressed(Keys.F12)) Screenshot("shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Tour?.Invoke(this, dt);
            base.Update(gameTime);
        }

        string _shotName;
        /// <summary>Saves the next rendered 640x360 frame to %APPDATA%/DarkMatterDeviants/shots.</summary>
        public void Screenshot(string name) => _shotName = name;
        /// <summary>Optional scripted tour used for automated visual checks (DMD_TOUR=1).</summary>
        public Action<GameRoot, float> Tour;

        public Vector2 ShakeOffset => new(MathF.Round(_shakeOff.X), MathF.Round(_shakeOff.Y));

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.SetRenderTarget(_canvas);
            GraphicsDevice.Clear(Pal.Void0);
            _scene?.Draw(SB);
            if (_fade > 0)
            {
                SB.Begin(samplerState: SamplerState.PointClamp);
                Gfx.Rect(0, 0, VW, VH, Color.Black * _fade);
                SB.End();
            }
            GraphicsDevice.SetRenderTarget(null);
            if (_shotName != null)
            {
                try
                {
                    var dir = System.IO.Path.Combine(Storage.Dir, "shots");
                    System.IO.Directory.CreateDirectory(dir);
                    using var fs = System.IO.File.Create(System.IO.Path.Combine(dir, _shotName + ".png"));
                    _canvas.SaveAsPng(fs, VW, VH);
                }
                catch { }
                _shotName = null;
            }
            GraphicsDevice.Clear(Color.Black);
            SB.Begin(samplerState: SamplerState.PointClamp);
            SB.Draw(_canvas, _dest, Color.White);
            SB.End();
            base.Draw(gameTime);
        }

        protected override void OnExiting(object sender, EventArgs args)
        {
            Storage.Save("settings.json", Settings);
            Storage.Save("profile.json", Profile);
            base.OnExiting(sender, args);
        }
    }
}
