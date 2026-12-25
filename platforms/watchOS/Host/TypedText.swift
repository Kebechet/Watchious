import Foundation

// What the host makes of a text that the user wrote, before C# gets it. Without SwiftUI, for the tests that need no watch.
extension String {
    // Counted as C# counts it, and not within an emoji or a letter with its accents.
    func shortened(to maxLength: Int) -> String {
        var length = 0
        return String(prefix {
            length += $0.utf16.count
            return length <= maxLength
        })
    }

    // The watch's keyboard makes a space of each line break in the text it was opened with. The ones before and after what the user
    // changed come back.
    func withLineBreaks(of old: String) -> String {
        let before = Array(old)
        let after = Array(self)
        guard before.contains(where: \.isNewline) else {
            return self
        }
        let isSame = { (kept: Character, typed: Character) in kept == typed || (kept.isNewline && typed == " ") }
        let shorter = min(before.count, after.count)
        let start = (0..<shorter).prefix { isSame(before[$0], after[$0]) }.count
        let end = (0..<(shorter - start)).prefix { isSame(before[before.count - 1 - $0], after[after.count - 1 - $0]) }.count
        return String(before[..<start] + after[start..<(after.count - end)] + before[(before.count - end)...])
    }
}
