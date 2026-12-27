import SwiftUI
import WidgetKit

@main
struct Widgets: WidgetBundle {
    var body: some Widget {
        StepsWidget()
    }
}

struct StepsWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "Steps", provider: StepsProvider()) { entry in
            StepsView(steps: entry.steps)
                .containerBackground(.blue.gradient, for: .widget)
                .widgetURL(URL(string: "probe:///week"))
        }
        .configurationDisplayName("Steps")
        .description("The steps of today")
        .supportedFamilies([.accessoryCircular, .accessoryCorner, .accessoryInline, .accessoryRectangular])
    }
}

struct StepsEntry: TimelineEntry {
    let date: Date
    let steps: Int
}

struct StepsProvider: TimelineProvider {
    func placeholder(in context: Context) -> StepsEntry {
        StepsEntry(date: .now, steps: 4200)
    }

    func getSnapshot(in context: Context, completion: @escaping (StepsEntry) -> Void) {
        completion(load())
    }

    func getTimeline(in context: Context, completion: @escaping (Timeline<StepsEntry>) -> Void) {
        completion(Timeline(entries: [load()], policy: .never))
    }

    private func load() -> StepsEntry {
        let store = UserDefaults(suiteName: "group.com.kebechet.watchious.probe")
        return StepsEntry(date: .now, steps: store?.integer(forKey: "steps") ?? -1)
    }
}

struct StepsView: View {
    let steps: Int
    @Environment(\.widgetFamily) private var family

    var body: some View {
        switch family {
        case .accessoryInline:
            Text("\(steps) steps")
        case .accessoryRectangular:
            VStack(alignment: .leading) {
                Text("Steps").font(.headline)
                Gauge(value: min(Double(steps), 10000), in: 0...10000) { Text("\(steps)") }
            }
        default:
            Gauge(value: min(Double(steps), 10000), in: 0...10000) { Text("steps") } currentValueLabel: { Text("\(steps)") }
                .gaugeStyle(.accessoryCircular)
        }
    }
}
