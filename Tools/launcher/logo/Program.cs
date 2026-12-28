using System.Globalization;
using SkiaSharp;

// Draws the mark of Astroport Deluxe, a gate with the Sun passing through it, and writes every file made from it:
//   dotnet run --project Tools/launcher/logo -- Launcher/Assets/Logo
// The shapes are only here. Up to 32 pixels the mark fills more of its tile, so that the gate stays open.

const float Centre = 128, Top = 124, Outer = 86, Inner = 53, Sun = 35, Foot = 212;
const string Apricot = "#ffc796", Vermilion = "#ff5a38", Cream = "#fff0dc", TileTop = "#2c0b11", TileFoot = "#14060a";
var gate = string.Create(CultureInfo.InvariantCulture,
    $"M{Centre - Outer} {Foot}V{Top}A{Outer} {Outer} 0 0 1 {Centre + Outer} {Top}V{Foot}H{Centre + Inner}V{Top}A{Inner} {Inner} 0 0 0 {Centre - Inner} {Top}V{Foot}Z");

var folder = args.Length > 0 ? args[0] : ".";
Directory.CreateDirectory(folder);

string Svg(bool tile) => string.Create(CultureInfo.InvariantCulture, $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="{(tile ? "0 0 256 256" : $"{Centre - Outer} {Top - Outer} {Outer * 2} {Foot - Top + Outer}")}">
      <defs>
        <linearGradient id="gate" x1="0" y1="0" x2="0" y2="1"><stop stop-color="{Apricot}"/><stop offset="1" stop-color="{Vermilion}"/></linearGradient>{(tile ? $"\n    <linearGradient id=\"tile\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop stop-color=\"{TileTop}\"/><stop offset=\"1\" stop-color=\"{TileFoot}\"/></linearGradient>" : "")}
      </defs>{(tile ? "\n  <rect width=\"256\" height=\"256\" rx=\"58\" fill=\"url(#tile)\"/>" : "")}
      <path d="{gate}" fill="url(#gate)"/>
      <circle cx="{Centre}" cy="{Top}" r="{Sun}" fill="{Cream}"/>
    </svg>

    """).Replace("\r\n", "\n");
File.WriteAllText(Path.Combine(folder, "astroport.svg"), Svg(true));
File.WriteAllText(Path.Combine(folder, "mark.svg"), Svg(false));
File.WriteAllBytes(Path.Combine(folder, "astroport.png"), Png(512));

// One .ico with a PNG for each size Windows asks for, from 100 to 400 %.
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var images = sizes.Select(Png).ToArray();
using (var file = new BinaryWriter(File.Create(Path.Combine(folder, "astroport.ico"))))
{
    file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)sizes.Length);
    var at = 6 + 16 * sizes.Length;
    for (var i = 0; i < sizes.Length; i++)
    {
        file.Write((byte)sizes[i]); file.Write((byte)sizes[i]); file.Write((ushort)0); // 256 is written as 0
        file.Write((ushort)1); file.Write((ushort)32); file.Write(images[i].Length); file.Write(at);
        at += images[i].Length;
    }
    foreach (var image in images) file.Write(image);
}

byte[] Png(int size)
{
    using var picture = new SKBitmap(size, size);
    using (var canvas = new SKCanvas(picture))
    {
        canvas.Scale(size / 256f);
        using var tile = new SKRoundRect(new SKRect(0, 0, 256, 256), 58);
        using var dark = Down(0, 256, TileTop, TileFoot);
        canvas.DrawRoundRect(tile, dark);
        if (size <= 32) canvas.Scale(1.2f, 1.2f, 128, 125);
        using var light = Down(Top - Outer, Foot, Apricot, Vermilion);
        using var path = SKPath.ParseSvgPathData(gate);
        canvas.DrawPath(path, light);
        using var sun = new SKPaint { IsAntialias = true, Color = SKColor.Parse(Cream) };
        canvas.DrawCircle(Centre, Top, Sun, sun);
    }
    using var image = SKImage.FromBitmap(picture);
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();
}

static SKPaint Down(float from, float to, string first, string last) => new()
{
    IsAntialias = true,
    Shader = SKShader.CreateLinearGradient(new(0, from), new(0, to), new[] { SKColor.Parse(first), SKColor.Parse(last) }, null, SKShaderTileMode.Clamp),
};
