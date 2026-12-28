"""Builds the web page: python site/build.py <folder> [--release release.json] [--site https://…/]

One page per language, from page.html and text/*.json. release.json is what
`gh release view <tag> --json tagName,assets` prints; without it the buttons lead to the releases on GitHub.
Only the standard library is needed.
"""
import argparse
import hashlib
import html
import json
import re
import shutil
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = "https://github.com/mauroalvare/astroport-deluxe"
LANGUAGES = ["en", "es", "pt", "fr", "de", "it", "pl", "ru", "ja", "zh"]
# Average FPS of AstroHybrid 1.2.41 and of this version, in the order of "better.places". See Docs/PERFORMANCE.md.
FPS = [(53, 61), (63, 77), (63, 89)]
MOST = max(max(pair) for pair in FPS)
SHOTS = ["sky-garden", "hoover", "galaxy", "az-tech", "creamy-canyon"]


def halves(items):
    """Two columns that stay put when one of their questions opens."""
    middle = (len(items) + 1) // 2
    return items[:middle], items[middle:]


def text(value: str) -> str:
    return html.escape(value, quote=True)


def release(file: str | None) -> dict:
    """The version, and for each system the address, the size in MB and the name of its package."""
    version = re.search(r"<Version>([^<]+)", (HERE.parent / "Launcher/Astroport.csproj").read_text(encoding="utf-8"))[1]
    found = {"version": version, "windows": None, "linux": None}
    if file:
        data = json.loads(Path(file).read_text(encoding="utf-8-sig"))
        found["version"] = data["tagName"].lstrip("v")
        for asset in data["assets"]:
            for system, end in (("windows", ".zip"), ("linux", ".tar.gz")):
                if asset["name"].endswith(end) and system in asset["name"].lower():
                    found[system] = {"url": asset["url"], "size": round(asset["size"] / 1_000_000)}
    return found


def page(code: str, words: dict, names: dict, out: dict, site: str, stamp: str) -> str:
    base = "" if code == "en" else "../"
    where = lambda c: site if c == "en" else f"{site}{c}/"
    link = lambda c: (base or "./") if c == "en" else f"{base}{c}/"
    row = lambda cells: f'<tr><th scope="row">{text(cells[0])}</th>' + "".join(f"<td>{text(c)}</td>" for c in cells[1:]) + "</tr>"
    values = {key: text(value) for key, value in words.items() if isinstance(value, str)}
    values |= {
        "lang": code, "base": base, "site": site, "canonical": where(code), "stamp": stamp, "repo": REPO,
        "original": "https://github.com/imnotsharingmyname/pcportastrobot", "donate": "https://ko-fi.com/justhappyguy",
        "alternates": "\n".join(f'<link rel="alternate" hreflang="{c}" href="{where(c)}">' for c in LANGUAGES)
                      + f'\n<link rel="alternate" hreflang="x-default" href="{site}">',
        "tongues": "".join(f'<li><a href="{link(c)}" hreflang="{c}" lang="{c}"' + (' aria-current="page"' if c == code else "") + f">{text(names[c])}</a></li>" for c in LANGUAGES),
        "windows.url": out["windows"]["url"] if out["windows"] else f"{REPO}/releases",
        "linux.link": f'<a class="other" id="linux" href="{out["linux"]["url"]}" data-long="{values["hero.linux"]}">Linux</a>' if out["linux"] else "",
        "bars": "".join(
            f'<div><h3>{text(place)}</h3><p class="bar" style="--w:{100 * a / MOST:.1f}"><i></i><span class="sr">AstroHybrid 1.2.41: </span>{a}</p>'
            f'<p class="bar new" style="--w:{100 * b / MOST:.1f}"><i></i><span class="sr">Astroport Deluxe: </span>{b}</p></div>'
            for place, (a, b) in zip(words["better.places"], FPS, strict=True)),
        "versus": "".join(map(row, words["versus"])),
        "needs": "".join(f'<tr><th scope="row">{text(a)}</th><td data-l="{values["needs.least"]}">{text(b)}</td><td data-l="{values["needs.better"]}">{text(c)}</td></tr>' for a, b, c in words["needs.rows"]),
        "shots": "".join(
            f'<a href="{base}img/{name}.webp"><img src="{base}img/{name}.webp" width="1920" height="804" loading="lazy" alt="{text(place)}"><span aria-hidden="true">{text(place)}</span></a>'
            for name, place in zip(SHOTS, words["pictures.places"], strict=True)),
        "steps": "".join(f"<li><h3>{text(a)}</h3><p>{text(b)}</p></li>" for a, b in words["install.steps"]),
        "problems": "".join(f"<li>{text(p)}</li>" for p in words["problems"]),
        "questions": "".join(f"<div>{''.join(half)}</div>" for half in halves(
            [f"<details><summary>{text(a)}</summary><p>{text(b)}</p></details>" for a, b in words["questions"]])),
        # The first visit goes to the language of the browser; the one chosen by hand is remembered.
        "redirect": "" if code != "en" else "<script>try{let k=" + json.dumps(LANGUAGES[1:]) + ",m=localStorage.getItem('language')||"
                    "navigator.languages.map(l=>l.slice(0,2).toLowerCase()).find(l=>l==='en'||k.includes(l));"
                    "if(k.includes(m))location.replace(m+'/'+location.hash)}catch{}</script>",
    }
    small = values["hero.small"].replace("{version}", text(out["version"]))
    # Without a published package there is no size to tell.
    values["hero.small"] = small.replace("{size}", str(out["windows"]["size"])) if out["windows"] else re.sub(r"[,、，]\s*[^,、，]*\{size\}[^,、，]*", "", small)
    made = re.sub(r"\{\{([\w.]+)\}\}", lambda m: values[m[1]], (HERE / "page.html").read_text(encoding="utf-8"))
    assert "{{" not in made
    return made


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("out", type=Path)
    parser.add_argument("--release")
    parser.add_argument("--site", default="https://mauroalvare.github.io/astroport-deluxe/")
    asked = parser.parse_args()
    words = {c: json.loads((HERE / f"text/{c}.json").read_text(encoding="utf-8")) for c in LANGUAGES}

    def shape(value):
        return [shape(v) for v in value] if isinstance(value, list) else type(value).__name__
    for code, one in words.items():
        for key, value in words["en"].items():
            if shape(one.get(key)) != shape(value):
                raise SystemExit(f"text/{code}.json: {key} does not match the English one")
        if extra := set(one) - set(words["en"]):
            raise SystemExit(f"text/{code}.json: unknown {sorted(extra)}")

    asked.out.mkdir(parents=True, exist_ok=True)
    for what in ("img", "fonts"):
        shutil.copytree(HERE / what, asked.out / what, dirs_exist_ok=True)
    stamp = hashlib.sha256(b"".join((HERE / n).read_bytes() for n in ("style.css", "script.js"))).hexdigest()[:8]
    for name in ("style.css", "script.js"):
        shutil.copy2(HERE / name, asked.out / name)
    (asked.out / ".nojekyll").touch()
    out = release(asked.release)
    names = {c: words[c]["language"] for c in LANGUAGES}
    for code in LANGUAGES:
        folder = asked.out if code == "en" else asked.out / code
        folder.mkdir(exist_ok=True)
        (folder / "index.html").write_text(page(code, words[code], names, out, asked.site, stamp), encoding="utf-8", newline="\n")
    print(f"{len(LANGUAGES)} pages in {asked.out}, version {out['version']}")


if __name__ == "__main__":
    main()
