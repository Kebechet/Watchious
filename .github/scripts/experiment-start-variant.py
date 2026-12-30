"""experiment-start-variant.py <checkout> <variant>: takes one suspect out of the watch host. The checkout has the marks already."""
import pathlib, subprocess, sys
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


def by_name():
    subprocess.run(["git", "apply", "--whitespace=nowarn", str(pathlib.Path(__file__).parent.resolve() / "by-name.patch")], cwd=sys.argv[1], check=True)


def linked():
    file = host / "WebAuthentication.swift"
    file.write_text(file.read_text(encoding="utf-8").replace("import Foundation\n", "import AuthenticationServices\nimport Foundation\n", 1)
                    + "\npublic func linkedByTheTest() -> AnyClass { ASWebAuthenticationSession.self }\n", encoding="utf-8")


variants = {
    "base": [],
    "no-sign-in": [no_sign_in],
    "by-name": [by_name],
    "by-name-linked": [by_name, linked],
}
for step in variants[sys.argv[2]]:
    step()
