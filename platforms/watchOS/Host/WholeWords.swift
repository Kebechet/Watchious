import SwiftUI

// A text that gets smaller instead of breaking a word in two that is wider than its place, on a small watch, with the largest text of
// its settings or in a language with longer words. SwiftUI only has a hyphen for the words of some languages, and none for a time.
// The Wear OS host does the same (WatchText.kt).
struct WholeWords: View {
    let text: MeasuredText
    // The text's size.
    let points: CGFloat

    init(_ text: MeasuredText, points: CGFloat = bodyPoints) {
        self.text = text
        self.points = points
    }

    init(_ text: String) {
        self.init(MeasuredText(text))
    }

    static var bodyPoints: CGFloat {
        UIFont.preferredFont(forTextStyle: .body).pointSize
    }

    var body: some View {
        let smallest = smallestScale(of: points)
        WholeWordsLayout(smallest: smallest) {
            text.text
                .minimumScaleFactor(smallest)
            text.words
                .minimumScaleFactor(smallest)
                .lineLimit(text.wordLines)
                .onlyMeasured()
        }
    }
}

// A text, and what its place must be wide enough for, each in a line of its own.
struct MeasuredText {
    let text: Text
    let words: Text
    let wordLines: Int

    private init(text: Text, words: Text, wordLines: Int) {
        self.text = text
        self.words = words
        self.wordLines = wordLines
    }

    init(text: Text, words: [String]) {
        self.init(text: text, words: Text(words.joined(separator: "\n")), wordLines: max(words.count, 1))
    }

    init(_ text: String) {
        self.init(text: Text(text).named(text), words: widestWords(in: text))
    }

    // One that SwiftUI writes itself, such as a time.
    init(onOneLine text: Text) {
        self.init(text: text, words: text, wordLines: 1)
    }

    func map(_ change: (Text) -> Text) -> MeasuredText {
        MeasuredText(text: change(text), words: change(words), wordLines: wordLines)
    }
}

extension Text {
    // For the test that looks at a page's texts, as SwiftUI doesn't tell it what they say.
    fileprivate func named(_ name: String) -> Text {
        #if DEBUG
        TextLayoutReporter.onTextLayouts == nil ? self : customAttribute(TextName(name: name))
        #else
        self
        #endif
    }

    // For the same test: a time that SwiftUI writes itself has no name, and says something else a second later.
    func shown(by node: UiNode) -> Text {
        #if DEBUG
        TextLayoutReporter.onTextLayouts == nil ? self : customAttribute(TextControl(id: node.id))
        #else
        self
        #endif
    }
}

#if DEBUG
struct TextName: TextAttribute {
    let name: String
}

struct TextControl: TextAttribute {
    let id: UInt32
}
#endif

extension View {
    // For a text that a Layout only wants to know the width of.
    func onlyMeasured() -> some View {
        hidden()
            #if DEBUG
            // Not one that the user sees (TextLayoutReporter).
            .transformPreference(Text.LayoutKey.self) { $0 = [] }
            #endif
    }
}

// The least size that Apple recommends on a watch: https://developer.apple.com/design/human-interface-guidelines/typography
func smallestScale(of points: CGFloat) -> CGFloat {
    min(1, 12 / points)
}

// The text, and what it must be wide enough for.
private struct WholeWordsLayout: Layout {
    let smallest: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let words = subviews[1].sizeThatFits(.unspecified)
        guard let width = proposal.width, width < words.width, width >= words.width * smallest else {
            return subviews[0].sizeThatFits(proposal)
        }
        // Not just the widths' ratio, as small letters are wider for their height.
        let scale = subviews[1].sizeThatFits(ProposedViewSize(width: width, height: nil)).height / words.height
        // SwiftUI makes a text smaller until it is no higher than this, which it is once the word is no longer broken. Its sizes are
        // rounded.
        let height = subviews[0].sizeThatFits(ProposedViewSize(width: width / scale + 1, height: nil)).height * scale + 0.1
        return subviews[0].sizeThatFits(ProposedViewSize(width: width, height: min(height, proposal.height ?? height)))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        // Its own size can be a hair less than what it needs again.
        subviews[0].place(at: bounds.origin, proposal: ProposedViewSize(width: bounds.width + 0.01, height: bounds.height + 0.01))
        subviews[1].place(at: bounds.origin, proposal: .unspecified)
    }

    func spacing(subviews: Subviews, cache: inout ()) -> ViewSpacing {
        subviews[0].spacing
    }
}

// The longest parts that a line can't end in. The one with the most letters isn't always the widest.
func widestWords(in text: String) -> [String] {
    let string = text as NSString
    let range = CFRange(location: 0, length: string.length)
    guard let tokenizer = CFStringTokenizerCreate(nil, string, range, kCFStringTokenizerUnitLineBreak, nil) else {
        return [text]
    }
    var words: [String] = []
    while !CFStringTokenizerAdvanceToNextToken(tokenizer).isEmpty {
        let part = CFStringTokenizerGetCurrentTokenRange(tokenizer)
        words.append(string.substring(with: NSRange(location: part.location, length: part.length)).trimmingCharacters(in: .whitespacesAndNewlines))
    }
    return Array(words.sorted { $0.count > $1.count }.prefix(3))
}
