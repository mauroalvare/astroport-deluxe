using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using Astroport.Motion;
using SkiaSharp;

namespace Astroport.Scene;

/// <summary>Where the camera is. Places are shares of the window; sizes are shares of its height.</summary>
public sealed record Shot(double X, double Y, double Radius, double SunX, double SunY, double Light,
    double StationX, double StationY, double StationSize, double StationLight, double Response = 0.85);

/// <summary>
/// The living sky behind the whole launcher. The springs of the camera run on the render thread, so the picture keeps
/// moving even while the interface is busy.
/// </summary>
public sealed class SkyView : Control
{
    private CompositionCustomVisual? _visual;
    private Shot? _pending;
    private bool _awake = true;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (ElementComposition.GetElementVisual(this) is not { } parent) return;
        _visual = parent.Compositor.CreateCustomVisual(new Handler(Read("body.webp"), Read("lights.webp")));
        ElementComposition.SetElementChildVisual(this, _visual);
        _visual.Size = new Vector(Bounds.Width, Bounds.Height);
        if (_pending is not null) _visual.SendHandlerMessage(_pending);
        _visual.SendHandlerMessage(_awake);
    }

    private static byte[] Read(string name)
    {
        using var stream = AssetLoader.Open(new Uri("avares://AstroHybrid/Assets/Sky/" + name));
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (_visual is not null) _visual.Size = new Vector(size.Width, size.Height);
        return base.ArrangeOverride(size);
    }

    /// <summary>Flies to another place; the first call only puts the camera there.</summary>
    public void Fly(Shot shot) { _pending = shot; _visual?.SendHandlerMessage(shot); }

    /// <summary>Stops drawing completely while the game runs or nobody can see the window.</summary>
    public bool Awake { get => _awake; set { if (_awake == value) return; _awake = value; _visual?.SendHandlerMessage(value); } }

    public void Lean(double x, double y) => _visual?.SendHandlerMessage(new Lean2(x, y));

    /// <summary>Times of the last frames in milliseconds, kept only while the launcher measures itself.</summary>
    internal static List<double>? Frames;

    private sealed record Lean2(double X, double Y);

    private sealed class Handler(byte[] body, byte[] lights) : CompositionCustomVisualHandler
    {
        private EclipsePainter? _painter;
        private SKImage? _body, _lights;
        private GRContext? _context;
        private SKSurface? _still;
        private double _stillTime = -1;
        private readonly SKPaint _paint = new() { FilterQuality = SKFilterQuality.Medium };
        private readonly SKPaint _glow = new() { FilterQuality = SKFilterQuality.Medium, BlendMode = SKBlendMode.Plus };
        private SpringState[] _s = [];
        private SpringState _leanX = new(0, 1.1), _leanY = new(0, 1.1), _birth = new(0, 1.6) { Target = 1 };
        private bool _awake = true, _ticking;
        private double _last = -1, _clock = 40;
        private double _quality = 1, _slow;
        private int _frame;
        private bool _shown;

        public override void OnMessage(object message)
        {
            switch (message)
            {
                case Shot shot:
                    double[] to = [shot.X, shot.Y, shot.Radius, shot.SunX, shot.SunY, shot.Light, shot.StationX, shot.StationY, shot.StationSize, shot.StationLight];
                    if (_s.Length == 0) _s = to.Select(v => new SpringState(v, shot.Response)).ToArray();
                    else for (var i = 0; i < to.Length; i++) { _s[i].Tune(shot.Response, 1); _s[i].Target = to[i]; }
                    if (Mover.Calm) for (var i = 0; i < _s.Length; i++) _s[i].Land();
                    break;
                case Lean2 lean:
                    (_leanX.Target, _leanY.Target) = (lean.X, lean.Y);
                    break;
                case bool awake:
                    _awake = awake;
                    _last = -1;
                    break;
            }
            if (!_awake || _ticking) return;
            _ticking = true;
            RegisterForNextAnimationFrameUpdate();
        }

        public override void OnAnimationFrameUpdate()
        {
            _ticking = false;
            if (!_awake) return;
            var now = CompositionNow.TotalSeconds;
            var dt = _last < 0 ? 0.008 : Math.Clamp(now - _last, 0, 0.05);
            // A card that cannot keep up gets a smaller sky instead of a slow one.
            if (_last >= 0 && _frame++ > 40)
            {
                _slow = _slow * 0.97 + (now - _last > 0.021 ? 0.03 : 0);
                if (_slow > 0.55 && _quality > 0.4) { _quality -= 0.25; _slow = 0; _frame = 0; _still?.Dispose(); _still = null; }
            }
            _last = now;
            _clock += dt;
            for (var i = 0; i < _s.Length; i++) _s[i].Step(dt);
            _leanX.Step(dt); _leanY.Step(dt); _birth.Step(dt);
            Invalidate();
            _ticking = true;
            RegisterForNextAnimationFrameUpdate();
        }

        private bool Moving => _s.Any(s => !s.Resting(0.0004)) || !_leanX.Resting(0.002) || !_leanY.Resting(0.002) || !_birth.Resting(0.002);

        public override void OnRender(ImmediateDrawingContext drawing)
        {
            if (_s.Length == 0 || drawing.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature feature) return;
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            var bounds = GetRenderBounds();
            var scale = canvas.TotalMatrix.ScaleX;
            float w = (float)Math.Round(bounds.Width * scale), h = (float)Math.Round(bounds.Height * scale);
            if (lease.GrContext != _context) Forget(lease.GrContext);
            canvas.Save();
            canvas.Scale(1 / scale);
            // The card takes a moment to learn the sky, which starts dark anyway: the interface does not wait for it.
            if (!_shown) { _shown = true; canvas.Clear(new SKColor(0x14, 0x06, 0x0a)); }
            else if (_context is null) DrawFlat(canvas, w, h);
            else
            {
                // At rest the sky only drifts, and 60 pictures a second are plenty; the interface on top keeps the
                // full rate of the display because it is drawn over the last picture.
                var fresh = _still is null || _stillTime < 0 || Moving || _clock - _stillTime >= 1 / 62.0;
                int iw = Math.Max(1, (int)(w * _quality)), ih = Math.Max(1, (int)(h * _quality));
                if (_still is null || _still.Canvas.DeviceClipBounds.Width != iw || _still.Canvas.DeviceClipBounds.Height != ih)
                {
                    _still?.Dispose();
                    _still = SKSurface.Create(_context, false, new SKImageInfo(iw, ih, SKColorType.Rgba8888, SKAlphaType.Opaque));
                    fresh = true;
                }
                if (_still is null) DrawFlat(canvas, w, h);
                else
                {
                    if (fresh) { Compose(_still.Canvas, iw, ih); _stillTime = _clock; }
                    if (_quality < 1) canvas.Scale(w / iw, h / ih);
                    canvas.DrawSurface(_still, 0, 0, _paint);
                }
            }
            canvas.Restore();
            if (Frames is { } frames)
            {
                frames.Add(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
            }
        }

        private void Forget(GRContext? context)
        {
            _context = context;
            _painter?.Dispose(); _painter = null;
            _body?.Dispose(); _body = null;
            _lights?.Dispose(); _lights = null;
            _still?.Dispose(); _still = null;
        }

        private void Compose(SKCanvas canvas, float w, float h)
        {
            _painter ??= new EclipsePainter();
            float V(int i) => (float)_s[i].Value;
            float lx = (float)_leanX.Value, ly = (float)_leanY.Value, birth = (float)Math.Clamp(_birth.Value, 0, 1);
            _painter.Draw(canvas, w, h, new SkyState
            {
                Time = (float)_clock, X = V(0) * w - lx * h * 0.010f, Y = V(1) * h - ly * h * 0.010f, Radius = V(2) * h,
                SunX = V(3), SunY = V(4), Corona = birth, Light = V(5),
                DriftX = -lx * h * 0.004f, DriftY = -ly * h * 0.004f,
            });
            var shown = V(9) * birth;
            if (shown < 0.01f) return;
            _body ??= Load(body);
            _lights ??= Load(lights);
            // The station floats: a slow roll and rise, and more parallax than the Moon because it is closer.
            float size = V(8) * h, tall = size * _body.Height / _body.Width;
            float x = V(6) * w - lx * h * 0.030f, y = V(7) * h - ly * h * 0.026f + MathF.Sin((float)_clock * 0.21f) * h * 0.004f;
            canvas.Save();
            canvas.Translate(x, y);
            canvas.RotateDegrees(MathF.Sin((float)_clock * 0.13f) * 0.55f);
            var place = new SKRect(-size / 2, -tall / 2, size / 2, tall / 2);
            _paint.Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(shown, 0, 1)));
            canvas.DrawImage(_body, place, _paint);
            _paint.Color = SKColors.White;
            var pulse = 0.80 + 0.13 * Math.Sin(_clock * 0.9) + 0.07 * Math.Sin(_clock * 2.3 + 1);
            _glow.Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(pulse * shown, 0, 1)));
            canvas.DrawImage(_lights, place, _glow);
            canvas.Restore();
        }

        private SKImage Load(byte[] file)
        {
            using var data = SKData.CreateCopy(file);
            using var image = SKImage.FromEncodedData(data);
            return image.ToTextureImage(_context!, true);
        }

        /// <summary>Without a graphics card the shader cannot run: the same sky in plain gradients.</summary>
        private void DrawFlat(SKCanvas canvas, float w, float h)
        {
            float x = (float)_s[0].Value * w, y = (float)_s[1].Value * h, r = (float)_s[2].Value * h;
            using var paint = new SKPaint { IsAntialias = true };
            using (var sky = SKShader.CreateRadialGradient(new SKPoint(x, y), r * 4.2f,
                [new SKColor(0xff, 0xe2, 0xc4), new SKColor(0xff, 0x7a, 0x50), new SKColor(0x8e, 0x1f, 0x1c), new SKColor(0x3a, 0x0d, 0x12), new SKColor(0x14, 0x06, 0x0a)],
                [0.235f, 0.262f, 0.34f, 0.52f, 1f], SKShaderTileMode.Clamp))
            {
                paint.Shader = sky;
                canvas.DrawRect(0, 0, w, h, paint);
                paint.Shader = null;
            }
            paint.Color = new SKColor(0x14, 0x06, 0x0a, (byte)(255 * (1 - Math.Clamp(_s[5].Value, 0, 1)) * 0.75));
            canvas.DrawRect(0, 0, w, h, paint);
            paint.Color = new SKColor(0x0d, 0x04, 0x07);
            canvas.DrawCircle(x, y, r, paint);
        }
    }
}
