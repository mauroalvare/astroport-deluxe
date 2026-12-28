using SkiaSharp;

namespace Astroport.Scene;

/// <summary>What the sky shows at one instant. Lengths are in pixels of the target.</summary>
public struct SkyState
{
    public float Time;
    /// <summary>Centre and radius of the Moon.</summary>
    public float X, Y, Radius;
    /// <summary>Sun offset from the Moon in Moon radii: 0 is totality, 2 a full Sun.</summary>
    public float SunX, SunY;
    /// <summary>0 hides the corona (the page is opening), 1 is full.</summary>
    public float Corona;
    /// <summary>Overall light: pages other than Home turn the sky down.</summary>
    public float Light;
    /// <summary>Pointer parallax of the stars, in pixels.</summary>
    public float DriftX, DriftY;
}

/// <summary>Draws the eclipse with one shader: stars, corona, prominences, Moon and Sun.</summary>
public sealed class EclipsePainter : IDisposable
{
    private readonly SKRuntimeEffect _effect;
    private readonly SKShader _noise;
    private readonly SKPaint _paint = new() { BlendMode = SKBlendMode.Src, FilterQuality = SKFilterQuality.Low };

    public EclipsePainter()
    {
        _effect = SKRuntimeEffect.Create(Source, out var error)
                  ?? throw new InvalidOperationException(error);
        _noise = MakeNoise();
    }

    public void Draw(SKCanvas canvas, float width, float height, in SkyState s)
    {
        var uniforms = new SKRuntimeEffectUniforms(_effect)
        {
            ["size"] = new[] { width, height },
            ["moon"] = new[] { s.X, s.Y, s.Radius },
            ["sun"] = new[] { s.SunX, s.SunY },
            ["drift"] = new[] { s.DriftX, s.DriftY },
            ["time"] = s.Time,
            ["corona"] = s.Corona,
            ["light"] = s.Light,
        };
        var children = new SKRuntimeEffectChildren(_effect) { ["noise"] = _noise };
        using var shader = _effect.ToShader(true, uniforms, children);
        _paint.Shader = shader;
        canvas.DrawRect(0, 0, width, height, _paint);
        _paint.Shader = null;
    }

    /// <summary>Four independent tileable noises in one 256×256 texture.</summary>
    private static SKShader MakeNoise()
    {
        const int size = 256;
        var random = new Random(20261228);
        var layers = new float[4][];
        for (var layer = 0; layer < 4; layer++)
        {
            var sum = new float[size * size];
            var amplitude = 1f;
            var total = 0f;
            for (var cells = layer < 2 ? 16 : 64; cells <= 256; cells *= 2, amplitude *= 0.55f)
            {
                var grid = new float[cells * cells];
                for (var i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
                total += amplitude;
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float fx = (float)x * cells / size, fy = (float)y * cells / size;
                    int ix = (int)fx, iy = (int)fy;
                    float ax = fx - ix, ay = fy - iy;
                    ax = ax * ax * (3 - 2 * ax); ay = ay * ay * (3 - 2 * ay);
                    float At(int gx, int gy) => grid[gy % cells * cells + gx % cells];
                    var top = At(ix, iy) + (At(ix + 1, iy) - At(ix, iy)) * ax;
                    var bottom = At(ix, iy + 1) + (At(ix + 1, iy + 1) - At(ix, iy + 1)) * ax;
                    sum[y * size + x] += amplitude * (top + (bottom - top) * ay);
                }
            }
            for (var i = 0; i < sum.Length; i++) sum[i] /= total;
            layers[layer] = sum;
        }

        using var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Opaque));
        unsafe
        {
            var p = (byte*)bitmap.GetPixels();
            for (var i = 0; i < size * size; i++, p += 4)
            {
                p[0] = (byte)(layers[0][i] * 255); p[1] = (byte)(layers[1][i] * 255);
                p[2] = (byte)(layers[2][i] * 255); p[3] = 255;
            }
        }
        using var image = SKImage.FromBitmap(bitmap);
        return image.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
    }

    public void Dispose()
    {
        _paint.Dispose();
        _noise.Dispose();
        _effect.Dispose();
    }

    private const string Source = """
        uniform float2 size;
        uniform float3 moon;
        uniform float2 sun;
        uniform float2 drift;
        uniform float time;
        uniform float corona;
        uniform float light;
        uniform shader noise;

        const float TAU = 6.2831853;

        // exp of a large negative number is not zero on every driver.
        float fade(float x) { return x > 30.0 ? 0.0 : exp(-x); }

        float ramp(float a, float b, float x) {
            float t = clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        float angle(float2 p) {
            float2 q = abs(p);
            float t = atan(min(q.x, q.y) / max(max(q.x, q.y), 0.00001));
            if (q.y > q.x) t = 1.5707963 - t;
            if (p.x < 0.0) t = 3.1415927 - t;
            return p.y < 0.0 ? -t : t;
        }

        float hash(float2 p) {
            float3 q = fract(float3(p.xyx) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        float wrap(float a) { return a - TAU * floor(a / TAU + 0.5); }

        // A helmet streamer: wide at the limb, drawn out to a thread far away.
        float streamer(float a, float r, float at, float width, float reach) {
            float d = wrap(a - at) / (width * (0.35 + 0.65 / (r * r)));
            return fade(min(d * d, 99.0)) * fade((r - 1.0) / reach);
        }

        // Light to colour: near black, wine, vermilion, apricot, cream.
        float3 heat(float x) {
            float3 c = float3(0.055, 0.016, 0.026);
            c = mix(c, float3(0.225, 0.043, 0.058), ramp(0.00, 0.16, x));
            c = mix(c, float3(0.600, 0.120, 0.098), ramp(0.10, 0.40, x));
            c = mix(c, float3(1.000, 0.353, 0.220), ramp(0.32, 0.72, x));
            c = mix(c, float3(1.000, 0.760, 0.560), ramp(0.66, 1.15, x));
            c = mix(c, float3(1.000, 0.945, 0.870), ramp(1.05, 1.80, x));
            return c;
        }

        float stars(float2 p) {
            float2 cell = floor(p / 46.0);
            float pick = hash(cell);
            if (pick < 0.80) return 0.0;
            float2 at = (cell + 0.15 + 0.7 * float2(hash(cell + 7.1), hash(cell + 3.7))) * 46.0;
            float d = length(p - at);
            float bright = pow(hash(cell + 11.3), 5.0);
            float twinkle = 0.85 + 0.15 * sin(time * (0.4 + hash(cell + 5.0)) + pick * 90.0);
            return fade(d * d / (0.45 + 1.1 * bright)) * (0.16 + 0.84 * bright) * twinkle;
        }

        half4 main(float2 xy) {
            float2 p = (xy - moon.xy) / moon.z;
            float r = length(p);
            float a = angle(p);
            float turn = a / TAU * 256.0;

            // How close to totality, 0..1, and which side the Sun is still showing on.
            float gap = length(sun);
            float total = 1.0 - ramp(0.0, 0.10, gap);
            float outer = max(r, 1.0);

            // Fine radial threads: the noise is stretched along the radius and leans a little.
            float lean = 5.0 * (outer - 1.0) * sin(a * 2.0 + 0.6);
            float flow = time * 0.35;
            float threads = 0.62 * sample(noise, float2(turn * 5.0 + lean, log(outer) * 7.0 - flow)).b
                          + 0.38 * sample(noise, float2(turn * 11.0 + lean * 2.0 + 31.0, log(outer) * 12.0 - flow * 1.6)).b;
            float broad = sample(noise, float2(turn + lean * 0.4, log(outer) * 5.0 - flow * 0.35)).r;
            float veil = sample(noise, float2(turn * 1.0 + 90.0, log(outer) * 3.0 - flow * 0.12)).g;

            float arms = streamer(a, outer, -2.62, 0.34, 1.30)
                       + streamer(a, outer, -0.42, 0.30, 1.55) * 0.95
                       + streamer(a, outer,  0.62, 0.26, 1.05) * 0.85
                       + streamer(a, outer,  2.50, 0.30, 1.20) * 0.90
                       + streamer(a, outer, -3.10, 0.16, 0.95) * 0.60
                       + streamer(a, outer, -1.32, 0.12, 0.60) * 0.42
                       + streamer(a, outer,  1.66, 0.13, 0.55) * 0.42;

            float breathe = 1.0 + 0.035 * sin(time * 0.31);
            float close = outer - 1.0;
            float inner = 1.15 * fade(close * 13.0) + 0.46 * fade(close * 4.2) + 0.13 * fade(close * 1.25);
            float comb = 0.42 + 1.16 * ramp(0.36, 0.64, threads);
            float rays = arms * (0.25 + 1.05 * ramp(0.30, 0.70, broad)) * comb * 0.60 * pow(outer, -0.9);
            float plumes = fade(close * 3.6) * comb * 0.20;
            float glow = (inner + rays + plumes) * (0.72 + 0.56 * veil) * breathe * corona;
            glow *= 0.10 + 0.90 * total;
            // Turned down like a camera would: less light keeps its colour, it does not go grey.
            glow *= 0.30 + 0.70 * light;

            // Dust far from the Sun, so the sky is never a flat colour.
            float haze = 0.085 * fade(0.62 * close) + 0.030 * (sample(noise, xy * 0.055 + drift * 0.03).r);

            float x = glow + haze * light;
            float edge = 1.0 / moon.z;
            float lit = ramp(1.0 - edge, 1.0 + edge, r);

            // Chromosphere and prominences: a thread of fire on the limb.
            float rim = fade(close * 155.0) * (0.55 + 0.9 * broad);
            float loops = 0.0;
            for (int i = 0; i < 4; i++) {
                float at = i == 0 ? -2.18 : i == 1 ? 0.18 : i == 2 ? 2.02 : -0.95;
                float tall = i == 0 ? 0.052 : i == 1 ? 0.036 : i == 2 ? 0.044 : 0.022;
                float d = clamp(wrap(a - at) / (tall * 1.15), -4.0, 4.0);
                float h = min(close / tall, 4.0);
                float arch = abs(length(float2(d, h * 0.9)) - 0.72 + 0.35 * (threads - 0.5));
                loops += fade(arch * arch * 26.0) * (h > 0.0 ? 1.0 : 0.0) * (0.7 + 0.6 * broad);
            }
            float fire = (rim * 1.05 + loops * 0.85) * (0.45 + 0.55 * light) * corona * (0.25 + 0.75 * total);

            float3 col = heat(x);
            col += float3(1.0, 0.20, 0.13) * fire * 0.62 * lit;

            float sky = stars(xy - drift) + 0.7 * stars((xy - drift * 0.55) * 1.7 + 311.0);
            col += float3(1.0, 0.90, 0.82) * sky * light * fade(glow * 5.0) * lit;

            // The Moon: earthshine and seas barely above black.
            float2 q = p * 64.0;
            float seas = ramp(0.42, 0.66, sample(noise, q * 0.55 + 40.0).r) * 0.6
                       + 0.4 * sample(noise, q * 2.1).b;
            float ball = sqrt(max(0.0, 1.0 - r * r));
            float3 ground = float3(0.036, 0.013, 0.018) + float3(0.040, 0.016, 0.018) * seas * (0.35 + 0.65 * ball);
            ground += float3(0.70, 0.16, 0.10) * fade(max(1.0 - r, 0.0) * 30.0) * 0.16 * corona * total;
            col = mix(ground, col, lit);

            // The Sun itself, when the Moon has not covered it.
            if (gap > 0.001) {
                float2 sp = p - sun;
                float disc = (1.0 - ramp(0.965 - edge * 1.5, 0.965 + edge * 1.5, length(sp))) * lit;
                float shown = ramp(0.03, 0.5, gap);
                float2 bead = sun / gap;
                float near = length(p - bead * 1.0);
                float flare = 0.055 / (near * near + 0.012) * (1.0 - shown) + 0.020 / (near + 0.05);
                float around = fade(max(0.0, length(sp) - 0.965) * 4.2) * shown;
                float on = ramp(0.0, 0.05, gap);
                col += float3(1.0, 0.62, 0.42) * (flare * on * 0.55 + around * 0.55) * mix(0.40 * (1.0 - shown) + 0.02, 1.0, lit);
                col = mix(col, float3(1.0, 0.955, 0.90), disc * on);
            }

            col *= 0.86 + 0.14 * light;
            float2 v = xy / size - 0.5;
            col *= 1.0 - 0.42 * dot(v, v);
            // A grain of noise hides the steps an 8-bit screen shows in dark gradients.
            col += (hash(xy + fract(time) * 61.0) - 0.5) / 190.0;
            return half4(half3(clamp(col, 0.0, 1.0)), 1.0);
        }
        """;
}
