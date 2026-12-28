import CoreLocation
import Foundation
import MapKit

// Apple Maps for Watchious.Maps (watchOS/AppleMaps.cs).

// The token of the question, 1 for an error, and the answer or the error's text.
public typealias WatchiousMapsCallback = @convention(c) (Int64, Int32, UnsafePointer<CChar>) -> Void

private final class WatchiousMaps: @unchecked Sendable {
    static let shared = WatchiousMaps()

    var callback: WatchiousMapsCallback?

    func answer(_ token: Int64, _ text: String) {
        callback?(token, 0, text)
    }

    func fail(_ token: Int64, _ error: any Error) {
        callback?(token, 1, error.localizedDescription)
    }
}

@_cdecl("watchious_maps_set_callback")
public func watchiousMapsSetCallback(_ callback: @escaping WatchiousMapsCallback) {
    WatchiousMaps.shared.callback = callback
}

// The numbers of the C# NavigationMode. An empty answer when Maps isn't opened.
@_cdecl("watchious_maps_open")
public func watchiousMapsOpen(_ latitude: Double, _ longitude: Double, _ name: UnsafePointer<CChar>?, _ navigationMode: Int32, _ token: Int64) {
    let name = name.map { String(cString: $0) }
    Task { @MainActor in
        let place = MKMapItem(location: CLLocation(latitude: latitude, longitude: longitude), address: nil)
        place.name = name
        let directions: String? = switch navigationMode {
        case 1: MKLaunchOptionsDirectionsModeDefault
        case 2: MKLaunchOptionsDirectionsModeCycling
        case 3: MKLaunchOptionsDirectionsModeDriving
        case 4: MKLaunchOptionsDirectionsModeTransit
        case 5: MKLaunchOptionsDirectionsModeWalking
        default: nil
        }
        let isOpened = place.openInMaps(launchOptions: directions.map { [MKLaunchOptionsDirectionsModeKey: $0] })
        WatchiousMaps.shared.answer(token, isOpened ? "opened" : "")
    }
}

@_cdecl("watchious_maps_find_address")
public func watchiousMapsFindAddress(_ latitude: Double, _ longitude: Double, _ token: Int64) {
    findPlaces(token) {
        try await MKReverseGeocodingRequest(location: CLLocation(latitude: latitude, longitude: longitude))?.mapItems
    }
}

@_cdecl("watchious_maps_find_location")
public func watchiousMapsFindLocation(_ address: UnsafePointer<CChar>, _ token: Int64) {
    let address = String(cString: address)
    findPlaces(token) {
        try await MKGeocodingRequest(addressString: address)?.mapItems
    }
}

private func findPlaces(_ token: Int64, _ find: @escaping @MainActor () async throws -> [MKMapItem]?) {
    Task { @MainActor in
        do {
            let places = try await find() ?? []
            let json = try JSONEncoder().encode(places.map(WatchiousPlace.init))
            WatchiousMaps.shared.answer(token, String(decoding: json, as: UTF8.self))
        } catch let error as MKError where error.code == .placemarkNotFound {
            WatchiousMaps.shared.answer(token, "[]")
        } catch {
            WatchiousMaps.shared.fail(token, error)
        }
    }
}

// MapKit's newer addressRepresentations has only whole lines, the town and the country. The parts come from the map item's placemark, which
// watchOS 26 deprecates without another source for them. By its name, so that the town and the country remain when Apple removes it.
private func addressParts(of place: MKMapItem) -> CLPlacemark? {
    let key = "placemark"
    return place.responds(to: NSSelectorFromString(key)) ? place.value(forKey: key) as? CLPlacemark : nil
}

private struct WatchiousPlace: Encodable {
    let latitude: Double
    let longitude: Double
    let name: String?
    let countryCode: String?
    let country: String?
    let postalCode: String?
    let adminArea: String?
    let subAdminArea: String?
    let locality: String?
    let subLocality: String?
    let thoroughfare: String?
    let subThoroughfare: String?

    init(_ place: MKMapItem) {
        let parts = addressParts(of: place)
        latitude = place.location.coordinate.latitude
        longitude = place.location.coordinate.longitude
        name = place.name
        countryCode = parts?.isoCountryCode
        country = parts?.country ?? place.addressRepresentations?.regionName
        postalCode = parts?.postalCode
        adminArea = parts?.administrativeArea
        subAdminArea = parts?.subAdministrativeArea
        locality = parts?.locality ?? place.addressRepresentations?.cityName
        subLocality = parts?.subLocality
        thoroughfare = parts?.thoroughfare
        subThoroughfare = parts?.subThoroughfare
    }
}
