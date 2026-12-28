using SkiaSharp;

// Prepares captures for the web page and the README:
//   dotnet run --project Tools/site/pictures -c Release -- resize  <in> <out.webp|.jpg|.png> <width> [quality] [x,y,w,h]
//                                                       -- moving  <folder of frames> <out.webp> <width> <fps> [quality] [x,y,w,h]

switch (args.FirstOrDefault())
{
    case "resize": Resize(args[1], args[2], int.Parse(args[3]), args.Length > 4 ? int.Parse(args[4]) : 82, args.Length > 5 ? args[5] : null); break;
    case "moving": Moving(args[1], args[2], int.Parse(args[3]), int.Parse(args[4]), args.Length > 5 ? int.Parse(args[5]) : 55, args.Length > 6 ? args[6] : null); break;
    default: Console.Error.WriteLine("resize | moving"); return 1;
}
return 0;

static void Save(SKBitmap picture, string path, int quality)
{
    var kind = Path.GetExtension(path).ToLowerInvariant() switch { ".jpg" => SKEncodedImageFormat.Jpeg, ".png" => SKEncodedImageFormat.Png, _ => SKEncodedImageFormat.Webp };
    using var image = SKImage.FromBitmap(picture);
    using var data = image.Encode(kind, quality);
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    File.WriteAllBytes(path, data.ToArray());
    Console.WriteLine($"{path}: {picture.Width} x {picture.Height}, {data.Size / 1024} KB");
}

static SKBitmap Fit(SKBitmap source, int width, SKRectI? part = null)
{
    var from = part ?? new SKRectI(0, 0, source.Width, source.Height);
    using var cut = new SKBitmap();
    source.ExtractSubset(cut, from);
    var height = (int)Math.Round((double)width * from.Height / from.Width);
    // Halving first keeps fine detail from flickering into jagged lines.
    var step = cut.Copy();
    while (step.Width >= width * 2)
    {
        var half = step.Resize(new SKImageInfo(step.Width / 2, step.Height / 2), SKFilterQuality.Medium);
        step.Dispose();
        step = half;
    }
    var done = step.Resize(new SKImageInfo(width, height), SKFilterQuality.High);
    step.Dispose();
    return done;
}

static SKRectI? Part(string? text)
{
    if (text is null) return null;
    var n = text.Split(',').Select(int.Parse).ToArray();
    return new SKRectI(n[0], n[1], n[0] + n[2], n[1] + n[3]);
}

static void Resize(string from, string to, int width, int quality, string? part)
{
    using var source = SKBitmap.Decode(from) ?? throw new InvalidDataException(from);
    using var small = Fit(source, width, Part(part));
    Save(small, to, quality);
}

// An animated WebP: each frame is a whole picture, wrapped as the format asks.
static void Moving(string folder, string path, int width, int fps, int quality, string? part)
{
    var frames = Directory.GetFiles(folder).Where(f => Path.GetExtension(f) is ".png" or ".jpg" or ".webp").Order(StringComparer.Ordinal).ToArray();
    using var body = new MemoryStream();
    using var write = new BinaryWriter(body);
    int w = 0, h = 0;
    void Three(int n) { write.Write((byte)n); write.Write((byte)(n >> 8)); write.Write((byte)(n >> 16)); }
    foreach (var frame in frames)
    {
        using var source = SKBitmap.Decode(frame);
        using var small = Fit(source, width, Part(part));
        (w, h) = (small.Width, small.Height);
        using var image = SKImage.FromBitmap(small);
        using var data = image.Encode(SKEncodedImageFormat.Webp, quality);
        var bytes = data.ToArray();
        // After RIFF, the size and WEBP come the chunks. A plain lossy file has only "VP8 ".
        var at = 12;
        while (System.Text.Encoding.ASCII.GetString(bytes, at, 4) is not ("VP8 " or "VP8L")) at += 8 + (BitConverter.ToInt32(bytes, at + 4) + 1 & ~1);
        var length = 8 + (BitConverter.ToInt32(bytes, at + 4) + 1 & ~1);
        write.Write("ANMF"u8); write.Write(16 + length);
        Three(0); Three(0); Three(w - 1); Three(h - 1); Three(1000 / fps); write.Write((byte)2);
        write.Write(bytes, at, length);
    }
    write.Flush();
    using var file = new BinaryWriter(File.Create(path));
    file.Write("RIFF"u8); file.Write(4 + 18 + 14 + (int)body.Length); file.Write("WEBP"u8);
    file.Write("VP8X"u8); file.Write(10); file.Write((byte)2); file.Write((byte)0); file.Write((byte)0); file.Write((byte)0);
    foreach (var n in new[] { w - 1, h - 1 }) { file.Write((byte)n); file.Write((byte)(n >> 8)); file.Write((byte)(n >> 16)); }
    file.Write("ANIM"u8); file.Write(6); file.Write(0xFF14060A); file.Write((ushort)0);
    file.Write(body.ToArray());
    Console.WriteLine($"{path}: {frames.Length} frames of {w} x {h}, {file.BaseStream.Length / 1024} KB");
}
