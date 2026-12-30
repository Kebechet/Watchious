"""experiment-start-marks.py <checkout>: lets the watch app's host mark the phases of its start in the log."""
import pathlib, sys
host = pathlib.Path(sys.argv[1]) / "platforms/watchOS/Host"


def change(name, *pairs):
    file = host / name
    text = file.read_text(encoding="utf-8")
    for old, new in pairs:
        assert text.count(old) == 1, (name, old, text.count(old))
        text = text.replace(old, new)
    file.write_text(text, encoding="utf-8")


change("AppStart.swift",
       ("    static func firstScreenIsReady() {",
        "    static func mark(_ phase: Int) {\n        let milliseconds = millisecondsSinceProcessStart()\n"
        "        signposter.emitEvent(\"Phase\", \"\\(phase) \\(milliseconds)\")\n    }\n\n    static func firstScreenIsReady() {"))
change("WatchiousHostApp.swift",
       ("        WatchiousNotifications.shared.attach()\n", "        AppStart.mark(1)\n        WatchiousNotifications.shared.attach()\n"),
       ("        watchious_start_runtime()\n", "        AppStart.mark(2)\n        watchious_start_runtime()\n        AppStart.mark(3)\n"),
       ("        if result != 0 {\n", "        AppStart.mark(4)\n        if result != 0 {\n"))
