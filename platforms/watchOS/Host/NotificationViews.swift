import SwiftUI
import UserNotifications
import WatchKit

// The notifications that the app draws itself (WatchiousAppBuilder.AddNotificationView in C#). watchOS asks for the category of each scene as
// the app starts, and for a class of its own for each, so there is a fixed number of them, and those that the app has no view for get a
// category that no notification has. C# draws the view as a "Notification" element beside the app's pages, with the number that the
// controller gave to the notification as its Id.
struct WatchiousNotificationScenes: Scene {
    var body: some Scene {
        scene(NotificationSlot0.self)
        scene(NotificationSlot1.self)
        scene(NotificationSlot2.self)
        scene(NotificationSlot3.self)
        scene(NotificationSlot4.self)
        scene(NotificationSlot5.self)
        scene(NotificationSlot6.self)
        scene(NotificationSlot7.self)
        scene(NotificationSlot8.self)
        scene(NotificationSlot9.self)
        scene(NotificationSlot10.self)
        scene(NotificationSlot11.self)
    }

    private func scene<Slot: NotificationSlot>(_ slot: Slot.Type) -> some Scene {
        WKNotificationScene(controller: NotificationController<Slot>.self, category: Slot.view?.categoryId ?? "watchious.unused.\(Slot.index)")
    }
}

// As many as NotificationViews.MaximumCount in C#.
private enum NotificationSlot0: NotificationSlot { static let index = 0 }
private enum NotificationSlot1: NotificationSlot { static let index = 1 }
private enum NotificationSlot2: NotificationSlot { static let index = 2 }
private enum NotificationSlot3: NotificationSlot { static let index = 3 }
private enum NotificationSlot4: NotificationSlot { static let index = 4 }
private enum NotificationSlot5: NotificationSlot { static let index = 5 }
private enum NotificationSlot6: NotificationSlot { static let index = 6 }
private enum NotificationSlot7: NotificationSlot { static let index = 7 }
private enum NotificationSlot8: NotificationSlot { static let index = 8 }
private enum NotificationSlot9: NotificationSlot { static let index = 9 }
private enum NotificationSlot10: NotificationSlot { static let index = 10 }
private enum NotificationSlot11: NotificationSlot { static let index = 11 }

@MainActor
private protocol NotificationSlot {
    static var index: Int { get }
}

private extension NotificationSlot {
    static var view: NotificationViewSettings? {
        let views = NotificationViewSettings.all
        return index < views.count ? views[index] : nil
    }
}

private struct NotificationViewSettings: Decodable {
    @MainActor static var all: [NotificationViewSettings] = []

    let categoryId: String
    let isInteractive: Bool
}

private final class NotificationController<Slot: NotificationSlot>: WKUserNotificationHostingController<NotificationLookView> {
    private var look: NotificationLook?

    override class var isInteractive: Bool {
        Slot.view?.isInteractive ?? false
    }

    override var body: NotificationLookView {
        NotificationLookView(look: look, store: .shared)
    }

    override func didReceive(_ notification: UNNotification) {
        look = NotificationLook(notification)
    }
}

// A notification for as long as watchOS keeps its controller.
@MainActor
final class NotificationLook {
    private static var lastId: Int64 = 0

    let id: Int64
    // What the watch would show without the app's view, until C# has drawn it.
    let title: String
    let body: String

    init(_ notification: UNNotification) {
        let request = notification.request
        Self.lastId += 1
        id = Self.lastId
        title = request.content.title
        body = request.content.body
        let content = NotificationContent(
            id: WatchiousNotifications.id(of: request) ?? 0,
            title: title,
            categoryId: request.content.categoryIdentifier,
            subtitle: request.content.subtitle.isEmpty ? nil : request.content.subtitle,
            body: body.isEmpty ? nil : body,
            data: WatchiousNotifications.data(of: request) ?? [:]
        )
        if let json = try? JSONEncoder().encode(content) {
            WatchiousEssentialsCallbacks.shared.notificationView?(id, String(decoding: json, as: UTF8.self))
        }
    }

    deinit {
        WatchiousEssentialsCallbacks.shared.notificationView?(id, nil)
    }
}

// As C# reads it (Watchious.Essentials.NotificationContent).
private struct NotificationContent: Encodable {
    let id: Int32
    let title: String
    let categoryId: String
    let subtitle: String?
    let body: String?
    let data: [String: String]
}

struct NotificationLookView: View {
    let look: NotificationLook?
    let store: WatchiousStore

    var body: some View {
        let stack = store.navigationStack
        let theme = AppTheme(stack: stack)
        VStack(spacing: 0) {
            if let children = stack?.notification(look)?.placedChildren {
                ForEach(children) { child in
                    NodeView(node: child, store: store)
                }
            } else if let look {
                Text(look.title)
                    .font(.headline)
                Text(look.body)
            }
        }
        .frame(maxWidth: .infinity)
        .modifier(FlowDirectionModifier(node: stack))
        .environment(\.appTheme, theme)
        .tint(theme.primary)
    }
}

private extension UiNode {
    func notification(_ look: NotificationLook?) -> UiNode? {
        guard let look else {
            return nil
        }
        return children.first { $0.type == "Notification" && $0.attribute("Id") == String(look.id) }
    }
}

@_cdecl("watchious_notifications_set_views")
public func watchiousNotificationsSetViews(_ json: UnsafePointer<CChar>) {
    do {
        let views = try JSONDecoder().decode([NotificationViewSettings].self, from: Data(String(cString: json).utf8))
        onMainThreadSync {
            MainActor.assumeIsolated {
                NotificationViewSettings.all = views
            }
        }
    } catch {
        hostLog.error("The notifications' views: \(String(describing: error), privacy: .public)")
    }
}
