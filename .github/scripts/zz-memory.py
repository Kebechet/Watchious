import os, pathlib, re, sys, time
src = pathlib.Path(".github/scripts/start-wear-apks.py").read_text(encoding="utf-8")
i = src.index("\n    def measure(self)")
end = src.index("\n\n\n", src.index("def open_and_leave"))
exec(compile(src[:end], "apks", "exec"))
KEYS = ["Java Heap", "Native Heap", "Code", "Stack", "Graphics", "Private Other", "System", "TOTAL PSS"]
out = pathlib.Path(sys.argv[1]); machine = int(sys.argv[2]); apk = sys.argv[3]
def dump(app, name, what):
    t = shell(f"dumpsys meminfo {app.package}")
    (out / f"{name}-{what.replace(' ', '')}.txt").write_text(t, encoding="utf-8")
    files = ", ".join(f"{k} {' '.join(re.search(r'^\s*' + re.escape(k) + r' mmap\s+(\d+)\s+(\d+)\s+(\d+)', t, re.M).groups())}" for k in [".dex", ".apk", ".oat"])
    print(f"VALUE m{machine} {name} {what}: " + ", ".join(f"{k} {int(re.search(k + r':\s+(\d+)', t)[1]) * 1024 / 1e6:.1f}" for k in KEYS) + " | " + files, flush=True)
def opt(app, name):
    t = shell("dumpsys package dexopt"); i = t.find(f"[{app.package}]")
    print("DEXOPT", f"m{machine}", name, " ".join(t[i:i+900].split())[:420], flush=True)
def log(app, name):
    lines = [l for l in adb("logcat", "-d").splitlines() if re.search(r"artd|dex2oat|ArtService|ArtManager|installd|Dexopt|dexopt|storage", l)]
    (out / f"{name}-artlog.txt").write_text("\n".join(lines), encoding="utf-8")
    print("\n".join(f"ART m{machine} {name} {l[:300]}" for l in lines[:25]), flush=True)
print("DF", shell("df -h /data /data/app; df /data"), flush=True)
print("PROPS", " ".join(l for l in shell("getprop").splitlines() if "cpu" in l or "dex2oat" in l or "dexopt" in l), shell("nproc"), flush=True)
print("STORAGE", shell("settings get global sys_storage_threshold_percentage; settings get global sys_storage_threshold_max_bytes; dumpsys diskstats | head -20"), flush=True)
class Mine(App):
    compiled = False
    def start(self):
        if not getattr(self, "seen", False):
            self.seen = True
            opt(self, self.label + "-installed")
            if self.compiled:
                print("COMPILE", shell(f"time cmd package compile -m speed-profile -f {self.package}"), flush=True)
                opt(self, self.label + "-compiled")
        return super().start()
kinds = [False]
for round in range(2):
    for compiled in kinds:
        app = Mine(apk, out); app.compiled = compiled
        app.label = name = f"{'compiled' if compiled else 'asitis'}-{round}"
        try: app.use()
        except Failure as e: print("FAILED", e, flush=True); log(app, name); continue
        dump(app, name, "at once"); opt(app, name + "-used"); log(app, name)
        print("STARTS", f"m{machine}", name, [app.start_cold() for _ in range(5)], flush=True)
