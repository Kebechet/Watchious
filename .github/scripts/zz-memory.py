import os, pathlib, re, sys, time
src = pathlib.Path(".github/scripts/start-wear-apks.py").read_text(encoding="utf-8")
i = src.index("\n    def measure(self)")
end = src.index("\n\n\n", src.index("def open_and_leave"))
exec(compile(src[:end], "apks", "exec"))
KEYS = ["Java Heap", "Native Heap", "Code", "Stack", "Graphics", "Private Other", "System", "TOTAL PSS"]
out = pathlib.Path(sys.argv[1]); machine = int(sys.argv[2])
def dump(app, name, what):
    t = shell(f"dumpsys meminfo {app.package}")
    (out / f"{name}-{what.replace(' ', '')}.txt").write_text(t, encoding="utf-8")
    print(f"VALUE m{machine} {name} {what}: " + ", ".join(f"{k} {int(re.search(k + r':\s+(\d+)', t)[1]) * 1024 / 1e6:.1f}" for k in KEYS), flush=True)
print("CPUS", os.cpu_count(), pathlib.Path("/proc/cpuinfo").read_text().split("model name")[1].splitlines()[0], flush=True)
apks = sys.argv[3:] if machine % 2 else sys.argv[:2:-1]
for round in range(2):
    for apk in apks:
        app = App(apk, out)
        name = f"{pathlib.Path(apk).parent.name}-{round}"
        try: app.use()
        except Failure as e: print("FAILED", e, flush=True); continue
        # Is it the time or the first question that adds memory?
        if round == 1: time.sleep(20)
        dump(app, name, "at once"); dump(app, name, "again"); time.sleep(20); dump(app, name, "20 s")
