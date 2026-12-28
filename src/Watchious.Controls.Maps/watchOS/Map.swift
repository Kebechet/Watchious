import MapKit
import SwiftUI

// The Map of C# (Map.cs): SwiftUI's own, which the finger moves and the crown zooms.
enum WatchiousMapViews: WatchiousNativeViewSource {
    static func register() {
        WatchiousNativeViews.register("Watchious.Map") { WatchiousMapView(view: $0) }
    }
}

struct WatchiousMapView: View {
    let view: WatchiousNativeView
    @State private var position = MapCameraPosition.automatic
    @State private var camera: MapCamera?
    // What the user moved the map to, and C# hasn't sent back yet.
    @State private var reportedRegions: [String] = []
    @State private var chosenPin: UInt32?

    var body: some View {
        let region = view.attribute("Region")
        let isFollowing = view.attribute("IsFollowingUser") == "true"
        Map(position: $position, interactionModes: interactionModes, selection: $chosenPin) {
            ForEach(parts("Polyline")) { line in
                MapPolyline(coordinates: MapText.path(of: line))
                    .stroke(line.color("StrokeColor") ?? .blue, style: StrokeStyle(lineWidth: lineWidth(of: line), lineCap: .round, lineJoin: .round))
            }
            ForEach(parts("Pin")) { pin in
                if let place = MapText.numbers(pin.attribute("Location")).flatMap(MapText.coordinate) {
                    Marker(pin.attribute("Label") ?? "", coordinate: place)
                        .tint(pin.color("Color") ?? .red)
                        .tag(pin.id)
                }
            }
            if view.attribute("IsShowingUser") == "true" {
                UserAnnotation()
            }
        }
        .mapStyle(style)
        .onAppear {
            show(region, isFollowing: isFollowing)
        }
        .onChange(of: region) {
            if let place = reportedRegions.firstIndex(where: { $0 == region }) {
                reportedRegions.removeFirst(place + 1)
            } else if !isFollowing {
                withAnimation {
                    show(region, isFollowing: false)
                }
            }
        }
        .onChange(of: isFollowing) {
            if isFollowing {
                withAnimation {
                    show(region, isFollowing: true)
                }
            } else if position.followsUserLocation, let camera {
                // The app has ended it. After the user did, the map is already where they moved it.
                position = .camera(camera)
            }
        }
        .onChange(of: position.followsUserLocation) { wasFollowing, isStillFollowing in
            if wasFollowing, !isStillFollowing, position.positionedByUser {
                view.dispatch("followingended")
            }
        }
        .onMapCameraChange(frequency: .onEnd) { context in
            camera = context.camera
            if position.positionedByUser {
                let text = MapText.text(of: context.region)
                reportedRegions = reportedRegions.suffix(9) + [text]
                view.dispatch("regionchanged", value: text)
            }
        }
        .onChange(of: chosenPin) {
            // Not chosen any more, so that the next tap on the same pin is one too.
            if let pin = parts("Pin").first(where: { $0.id == chosenPin }) {
                pin.dispatch("clicked")
                chosenPin = nil
            }
        }
    }

    private var interactionModes: MapInteractionModes {
        var modes: MapInteractionModes = []
        if view.attribute("IsScrollEnabled") != "false" {
            modes.insert(.pan)
        }
        if view.attribute("IsZoomEnabled") != "false" {
            modes.insert(.zoom)
        }
        return modes
    }

    private var style: MapStyle {
        switch view.attribute("MapType") {
        case "Satellite":
            return .imagery
        case "Hybrid":
            return .hybrid
        default:
            return .standard
        }
    }

    private func parts(_ name: String) -> [WatchiousNativePart] {
        view.parts.filter { $0.name == name }
    }

    private func lineWidth(of line: WatchiousNativePart) -> CGFloat {
        line.attribute("StrokeWidth").flatMap(Double.init).map { CGFloat($0) } ?? 4
    }

    // Without a region, all of the pins and lines.
    private func show(_ region: String?, isFollowing: Bool) {
        let place = MapText.numbers(region).flatMap(MapText.region).map { MapCameraPosition.region($0) } ?? .automatic
        position = isFollowing ? .userLocation(fallback: place) : place
    }
}

// Whole millionths of a degree (MapText.cs).
private enum MapText {
    static func numbers(_ text: String?) -> [Double]? {
        text.map { $0.split(separator: " ").compactMap { Double($0) }.map { $0 / 1_000_000 } }
    }

    static func text(of region: MKCoordinateRegion) -> String {
        [region.center.latitude, region.center.longitude, region.span.latitudeDelta, region.span.longitudeDelta]
            .map { String(Int(($0 * 1_000_000).rounded())) }
            .joined(separator: " ")
    }

    static func coordinate(_ numbers: [Double]) -> CLLocationCoordinate2D? {
        numbers.count < 2 ? nil : CLLocationCoordinate2D(latitude: numbers[0], longitude: numbers[1])
    }

    static func region(_ numbers: [Double]) -> MKCoordinateRegion? {
        guard numbers.count == 4, let center = coordinate(numbers) else {
            return nil
        }
        return MKCoordinateRegion(center: center, span: MKCoordinateSpan(latitudeDelta: numbers[2], longitudeDelta: numbers[3]))
    }

    // In pieces, each of which has a position and how far each next one is from the one before it.
    @MainActor
    static func path(of line: WatchiousNativePart) -> [CLLocationCoordinate2D] {
        var path: [CLLocationCoordinate2D] = []
        var index = 0
        while let piece = line.attribute("Path\(index)") {
            var latitude = 0
            var longitude = 0
            let steps = piece.split(separator: " ").compactMap { Int($0) }
            for place in stride(from: 0, to: steps.count - 1, by: 2) {
                latitude += steps[place]
                longitude += steps[place + 1]
                path.append(CLLocationCoordinate2D(latitude: Double(latitude) / 1_000_000, longitude: Double(longitude) / 1_000_000))
            }
            index += 1
        }
        return path
    }
}
