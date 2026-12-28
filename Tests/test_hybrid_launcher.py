"""Runs the real Run-AstroHybrid.bat with a harmless program in the place of the game, which prints what it was given."""
import os
import pathlib
import shutil
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
GCC = shutil.which("gcc")
PRESET = next((p for p in (ROOT / "Build/RunHybrid/u59-preset.cmd", ROOT / "Source/hybrid/u59-preset.cmd") if p.is_file()), None)
GAME = r"""
#include <stdio.h>
#include <stdlib.h>
#include <windows.h>
static const char* value(const char* key) {
    const char* v = getenv(key);
    return v ? v : "<unset>";
}
int main(int argc, char** argv) {
    printf("priority=%s\nspin=%s\ncold=%s\nprocess=%lu\nargs=",
           value("KYTY_DRAW_PREP_PRIORITY"), value("KYTY_DRAW_PREP_SPIN_US"),
           value("KYTY_DRAW_PREP_COLD_SPIN_US"),
           (unsigned long)GetPriorityClass(GetCurrentProcess()));
    for (int i = 1; i < argc; i++) {
        printf("%s%s", i > 1 ? "," : "", argv[i]);
    }
    printf("\n");
    return 0;
}
"""
CLEAN = ("KYTY_DRAW_PREP_PRIORITY", "KYTY_DRAW_PREP_SPIN_US", "KYTY_DRAW_PREP_COLD_SPIN_US",
         "ASTROHYBRID_DRAW_PREP_TUNING", "ASTROHYBRID_PRIORITY", "ASTROHYBRID_EXE",
         "ASTROHYBRID_SKIP_INTRO", "ASTROHYBRID_SKIP_TO_TITLE")
CASES = [
    ("default", {}, ("2", "10", "5", "")),
    ("explicit-off", {"ASTROHYBRID_DRAW_PREP_TUNING": "0"},
     ("<unset>", "<unset>", "<unset>", "")),
    ("enabled", {"ASTROHYBRID_DRAW_PREP_TUNING": "1"}, ("2", "10", "5", "")),
    ("overrides", {"ASTROHYBRID_DRAW_PREP_TUNING": "1", "KYTY_DRAW_PREP_PRIORITY": "2",
                   "KYTY_DRAW_PREP_SPIN_US": "25", "KYTY_DRAW_PREP_COLD_SPIN_US": "15"},
     ("2", "25", "15", "")),
    ("skip-intro", {"ASTROHYBRID_SKIP_INTRO": "1"}, ("2", "10", "5", "-skipIntro")),
    ("skip-to-title", {"ASTROHYBRID_SKIP_TO_TITLE": "1"}, ("2", "10", "5", "-title")),
    ("both-skips", {"ASTROHYBRID_SKIP_INTRO": "1", "ASTROHYBRID_SKIP_TO_TITLE": "1"},
     ("2", "10", "5", "-skipIntro")),
]


@unittest.skipUnless(os.name == "nt" and GCC and PRESET, "needs Windows, gcc in PATH and u59-preset.cmd in Build/RunHybrid")
class HybridLauncherTests(unittest.TestCase):
    def test_the_game_gets_what_was_asked(self):
        env = {key: value for key, value in os.environ.items() if key not in CLEAN}
        with tempfile.TemporaryDirectory(prefix="launcher-smoke-", ignore_cleanup_errors=True) as folder:
            work = pathlib.Path(folder)
            run = work / "Build" / "RunHybrid"
            run.mkdir(parents=True)
            shutil.copy2(ROOT / "Run-AstroHybrid.bat", work)
            shutil.copy2(PRESET, run)
            (work / "env.c").write_text(GAME, encoding="ascii")
            subprocess.run([GCC, str(work / "env.c"), "-o", str(run / "AstroBot.exe")], check=True)
            for name, values, expected in CASES:
                with self.subTest(name):
                    result = subprocess.run(["cmd.exe", "/d", "/c", str(work / "Run-AstroHybrid.bat")], cwd=work, env=env | values, capture_output=True, text=True)
                    self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
                    lines = (work / "Logs" / "hybrid-run.out.log").read_text().splitlines()
                    actual = dict(line.split("=", 1) for line in lines if "=" in line)
                    self.assertEqual(tuple(actual[key] for key in ("priority", "spin", "cold", "args")), expected)
                    self.assertEqual(actual["process"], "32768")


if __name__ == "__main__":
    unittest.main()
