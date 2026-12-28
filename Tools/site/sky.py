"""Draws the sky of the web page with the launcher's own shader, in a headless browser.

    python Tools/site/sky.py site/img        writes sky.webp (the corona, fading into the page) and card.jpg (for shared links)

The shader is read from Launcher/Scene/EclipsePainter.cs, so the page and the launcher cannot drift apart.
BROWSER_EXE chooses the browser; Edge by default."""
import base64, os, pathlib, re, shutil, subprocess, sys, tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
BROWSER = os.environ.get("BROWSER_EXE") or r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"


def shader():
    source = (ROOT / "Launcher/Scene/EclipsePainter.cs").read_text(encoding="utf-8")
    body = re.search(r'const string Source = """\n(.*?)\n\s*""";', source, re.S).group(1)
    body = re.sub(r"\bfloat([23])\b", r"vec\1", body).replace("uniform shader noise;", "uniform sampler2D noise;")
    body = re.sub(r"\bsample\(noise, ", "grain(", body).replace("half4 main(vec2 xy) {", "vec4 paint(vec2 xy) {")
    body = body.replace("half4(half3(", "vec4(vec3(")
    body = body.replace("const float TAU", "vec4 grain(vec2 p) { return texture(noise, p / 256.0); }\n        const float TAU", 1)
    return ("#version 300 es\nprecision highp float;\nout vec4 colour;\nuniform float clear;\n" + body + """
void main() {
    vec2 xy = vec2(gl_FragCoord.x, size.y - gl_FragCoord.y);
    float far = length(xy - moon.xy) / (size.x * 0.5);
    float a = clear > 0.5 ? 1.0 - smoothstep(0.5, 1.0, far) : 1.0;
    colour = vec4(paint(xy).rgb * a, a);
}""")


PAGE = r"""<!doctype html><meta charset="utf-8"><style>%(faces)s
#card{position:relative;width:1280px;height:640px}</style><body><script>
const frag = %(shader)s;
function noise() {
  let seed = 20261228; const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296;
  const n = 256, out = new Uint8Array(n * n * 4).fill(255);
  for (let layer = 0; layer < 3; layer++) {
    const sum = new Float32Array(n * n); let amp = 1, total = 0;
    for (let cells = layer < 2 ? 16 : 64; cells <= 256; cells *= 2, amp *= .55) {
      const grid = Float32Array.from({length: cells * cells}, rnd); total += amp;
      const at = (x, y) => grid[y %% cells * cells + x %% cells];
      for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
        const fx = x * cells / n, fy = y * cells / n, ix = fx | 0, iy = fy | 0; let ax = fx - ix, ay = fy - iy;
        ax = ax * ax * (3 - 2 * ax); ay = ay * ay * (3 - 2 * ay);
        const top = at(ix, iy) + (at(ix + 1, iy) - at(ix, iy)) * ax, low = at(ix, iy + 1) + (at(ix + 1, iy + 1) - at(ix, iy + 1)) * ax;
        sum[y * n + x] += amp * (top + (low - top) * ay);
      }
    }
    for (let i = 0; i < n * n; i++) out[i * 4 + layer] = sum[i] / total * 255;
  }
  return out;
}
const grains = noise();
function sky(w, h, x, y, r, clear) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  const gl = c.getContext('webgl2', {preserveDrawingBuffer: true, antialias: false}), p = gl.createProgram();
  for (const [kind, text] of [[gl.VERTEX_SHADER, '#version 300 es\nvoid main(){vec2 p=vec2(gl_VertexID%%2,gl_VertexID/2)*4.-1.;gl_Position=vec4(p,0,1);}'], [gl.FRAGMENT_SHADER, frag]]) {
    const s = gl.createShader(kind); gl.shaderSource(s, text); gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(s)); gl.attachShader(p, s);
  }
  gl.linkProgram(p); gl.useProgram(p); gl.viewport(0, 0, w, h);
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture()); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 256, 256, 0, gl.RGBA, gl.UNSIGNED_BYTE, grains);
  for (const k of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, k, gl.LINEAR);
  const u = n => gl.getUniformLocation(p, n);
  gl.uniform2f(u('size'), w, h); gl.uniform3f(u('moon'), x, y, r); gl.uniform1f(u('time'), 40); gl.uniform1f(u('corona'), 1); gl.uniform1f(u('light'), 1); gl.uniform1f(u('clear'), clear ? 1 : 0);
  gl.drawArrays(gl.TRIANGLES, 0, 3); return c;
}
const keep = (id, url) => { const e = document.createElement('pre'); e.id = id; e.textContent = url; document.body.append(e); };
const load = src => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = no; i.src = src; });
(async () => {
  try {
    const side = %(side)d;
    keep('sky', sky(side, side, side / 2, side / 2, side / 5, true).toDataURL('image/webp', .82));
    await Promise.all(['700 74px Unbounded', '600 30px Manrope'].map(f => document.fonts.load(f)));
    const c = document.createElement('canvas'); c.width = 1280; c.height = 640; const g = c.getContext('2d'); g.imageSmoothingQuality = 'high';
    g.drawImage(sky(1280, 640, 930, 290, 196, false), 0, 0);
    const station = await load('%(station)s'), logo = await load('%(logo)s');
    g.drawImage(station, 560, 190, 590, 590 * station.height / station.width); g.drawImage(logo, 64, 64, 76, 76);
    g.fillStyle = '#fff0dc'; g.font = '700 74px Unbounded'; g.fillText('Astroport', 60, 292); g.fillStyle = '#ffc796'; g.fillText('Deluxe', 60, 376);
    g.fillStyle = '#fff0dc'; g.font = '600 30px Manrope'; g.fillText('Unofficial PC port of Astro Bot', 64, 444); g.fillText('for Windows and Linux', 64, 484);
    keep('card', c.toDataURL('image/jpeg', .9));
  } catch (e) { keep('error', String(e && e.stack || e)); }
  document.title = 'done';
})();
</script>"""


def data(path, kind):
    return f"data:{kind};base64," + base64.b64encode((ROOT / path).read_bytes()).decode()


def main(out, side=2000):
    import json
    faces = "".join(f"@font-face{{font-family:{f};font-weight:{w};src:url({data(f'Launcher/Assets/Fonts/{f}-{w}.ttf', 'font/ttf')})}}" for f, w in (("Unbounded", 700), ("Manrope", 600)))
    page = PAGE % dict(shader=json.dumps(shader()), faces=faces, side=side, station=data("Launcher/Assets/Sky/body.webp", "image/webp"), logo=data("Launcher/Assets/Logo/astroport.png", "image/png"))
    work = pathlib.Path(tempfile.mkdtemp(prefix="astroport-sky-"))
    try:
        (work / "sky.html").write_text(page, encoding="utf-8")
        dom = subprocess.run([BROWSER, "--headless=new", "--use-angle=d3d11", "--ignore-gpu-blocklist", f"--user-data-dir={work / 'profile'}", "--virtual-time-budget=20000",
                              "--timeout=60000", "--dump-dom", (work / "sky.html").as_uri()], capture_output=True, timeout=120).stdout.decode("utf-8", "replace")
    finally:
        shutil.rmtree(work, ignore_errors=True)
    if error := re.search(r'<pre id="error">(.*?)</pre>', dom, re.S):
        sys.exit(error.group(1))
    out = pathlib.Path(out); out.mkdir(parents=True, exist_ok=True)
    for name, file in (("sky", "sky.webp"), ("card", "card.jpg")):
        found = re.search(rf'<pre id="{name}">data:[^,]+,(.*?)</pre>', dom, re.S)
        if not found: sys.exit(f"{name} was not drawn")
        (out / file).write_bytes(base64.b64decode(found.group(1))); print(out / file, (out / file).stat().st_size // 1024, "KB")


main(sys.argv[1] if len(sys.argv) > 1 else "site/img")
