"""experiment-start-variant.py <checkout> <variant>: takes one suspect out of the watch host. The checkout has the marks already."""
import pathlib, re, sys
host = pathlib.Path(sys.argv[1]) / "platforms/watchOS/Host"


def change(name, *pairs):
    file = host / name
    text = file.read_text(encoding="utf-8").replace("\r\n", "\n")
    for old, new in pairs:
        assert text.count(old) == 1, (name, old, text.count(old))
        text = text.replace(old, new)
    file.write_text(text, encoding="utf-8")


def no_sign_in():
    (host / "WebAuthentication.swift").write_text('''import Foundation
@_cdecl("watchious_web_authentication_start")
public func watchiousWebAuthenticationStart(
    _ url: UnsafePointer<CChar>, _ scheme: UnsafePointer<CChar>, _ host: UnsafePointer<CChar>, _ path: UnsafePointer<CChar>, _ isEphemeral: Int32, _ token: Int64
) {}
@_cdecl("watchious_web_authentication_stop")
public func watchiousWebAuthenticationStop() {}
@_cdecl("watchious_web_authentication_answer")
public func watchiousWebAuthenticationAnswer() -> UnsafeMutablePointer<CChar>? { nil }
''', encoding="utf-8")


def no_now_playing():
    change("NodeView.swift", ("            NowPlayingView()\n", "            EmptyView()\n"))


def no_transform():
    change("ViewProperties.swift", ("        .modifier(TransformModifier(node: node))\n", ""))


def no_placeholder():
    change("ViewProperties.swift",
           ("        .modifier(WholePlaceholderModifier(node: node))\n        .redacted(reason: node.isPlaceholder ? .placeholder : [])\n", ""))
    change("NodeView.swift",
           ("    @Environment(\\.redactionReasons) private var redactionReasons\n", ""),
           ("!redactionReasons.contains(.placeholder), ", ""))


def no_opacity_motion():
    change("ViewProperties.swift", ("        .animation(node.motion(\"Opacity\", canMove: canMove)) {\n", "        .animation(animation) {\n"))


def no_crown():
    change("NavigationStackView.swift", ("        .modifier(CrownReceiver(crown: crown, page: screen.page, store: store))\n", ""))


variants = {
    "base": [],
    "no-sign-in": [no_sign_in],
    "no-now-playing": [no_now_playing],
    "no-transform": [no_transform],
    "no-placeholder": [no_placeholder],
    "no-crown": [no_crown],
    "none-of-them": [no_sign_in, no_now_playing, no_transform, no_placeholder, no_opacity_motion, no_crown],
}
for step in variants[sys.argv[2]]:
    step()
