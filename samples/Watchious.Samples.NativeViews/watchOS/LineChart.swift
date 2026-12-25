import Charts
import SwiftUI

enum ChartViews: WatchiousNativeViewSource {
    static func register() {
        WatchiousNativeViews.register("LineChart") { LineChart(view: $0) }
    }
}

// Each value is drawn at its index. A finger on the chart selects the nearest one.
struct LineChart: View {
    let view: WatchiousNativeView
    @State private var touchedIndex: Int?

    var body: some View {
        let values = (view.attribute("Values") ?? "").split(separator: " ").compactMap { Double($0) }
        let color = view.color("LineColor") ?? .green
        Chart {
            ForEach(values.indices, id: \.self) { index in
                LineMark(x: .value("Index", index), y: .value("Value", values[index]))
                    .foregroundStyle(color)
            }
            if let selected = view.attribute("SelectedIndex").flatMap(Int.init), values.indices.contains(selected) {
                PointMark(x: .value("Index", selected), y: .value("Value", values[selected]))
                    .foregroundStyle(color)
            }
        }
        .chartYScale(domain: .automatic(includesZero: false))
        .chartXAxis(.hidden)
        .chartXSelection(value: $touchedIndex)
        .chartGesture { chart in
            DragGesture(minimumDistance: 0)
                .onChanged { chart.selectXValue(at: $0.location.x) }
        }
        .onChange(of: touchedIndex) { _, index in
            if let index {
                view.dispatch("selected", value: String(index))
            }
        }
    }
}
