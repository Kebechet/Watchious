import Foundation
import Observation

// Observable, so a patch re-renders only the views that read what it changed.
@Observable
final class UiNode: Identifiable {
    static let textType = "#text"

    let id: UInt32
    let type: String
    var attributes: [String: String] = [:]
    var events: [String: UInt64] = [:]
    var children: [UiNode] = []
    var text: String?
    @ObservationIgnored weak var parent: UiNode?
    // Of a List, ScrollView, page or tab, until it is there.
    var scrollRequests: [ScrollRequest] = []

    init(id: UInt32, type: String) {
        self.id = id
        self.type = type
    }

    // A Label's text: its text children joined, so a value change updates just that part.
    var joinedText: String {
        children.filter { $0.type == Self.textType }.map { $0.text ?? "" }.joined()
    }

    #if DEBUG
    // Only a test sets it, to see that each control reads what C# sends it (Tests/Simulator/GoldenRuntime.swift).
    nonisolated(unsafe) static var onAttributeRead: ((_ type: String, _ name: String) -> Void)?
    #endif

    func attribute(_ name: String) -> String? {
        #if DEBUG
        Self.onAttributeRead?(type, name)
        #endif
        return attributes[name]
    }

    func eventHandlerId(_ name: String) -> UInt64? {
        events[name]
    }

    func first(ofType type: String) -> UiNode? {
        first { $0.type == type }
    }

    func first(where predicate: (UiNode) -> Bool) -> UiNode? {
        for child in children {
            if predicate(child) {
                return child
            }
            if let match = child.first(where: predicate) {
                return match
            }
        }
        return nil
    }
}
