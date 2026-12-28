import CoreBluetooth
import Foundation

// Core Bluetooth for Watchious.Bluetooth (watchOS/CoreBluetoothBackend.cs).

// The token of the call, and the error's text or the answer (AppleBluetoothMessages.cs).
public typealias WatchiousBluetoothAnswerCallback = @convention(c) (Int64, UnsafePointer<CChar>?, UnsafePointer<CChar>?) -> Void
// What a device tells by itself, as WatchiousBluetoothEvent.
public typealias WatchiousBluetoothEventCallback = @convention(c) (UnsafePointer<CChar>) -> Void

// A device that was found, a new value, or with neither a signal nor a value a connection that is gone.
private struct WatchiousBluetoothEvent: Encodable {
    let device: String
    var name: String?
    var signal: Int?
    var services: [String]?
    var service: String?
    var characteristic: String?
    var value: Data?
}

private struct WatchiousBluetoothConnection: Encodable {
    struct Characteristic: Encodable {
        let service: String
        let id: String
        let properties: UInt
    }

    let name: String?
    let longestWrite: Int
    let characteristics: [Characteristic]
}

private final class WatchiousBluetooth: NSObject, CBCentralManagerDelegate, CBPeripheralDelegate, @unchecked Sendable {
    static let shared = WatchiousBluetooth()

    private struct Operation {
        let token: Int64
        let characteristic: CBCharacteristic
        var isRead = false
        // For a write that waits until Core Bluetooth takes it.
        var unsent: Data?
    }

    // Everything happens on this queue, what Core Bluetooth calls too.
    private let queue = DispatchQueue(label: "watchious.bluetooth")
    private var manager: CBCentralManager?
    private var answered: WatchiousBluetoothAnswerCallback?
    private var happened: WatchiousBluetoothEventCallback?
    private var waitingForState: [Int64] = []
    // Of the search that goes on. Empty for all devices.
    private var searchedServices: [CBUUID]?
    // Core Bluetooth forgets a device that nobody keeps.
    private var devices: [UUID: CBPeripheral] = [:]
    private var connecting: [UUID: Int64] = [:]
    private var connected: Set<UUID> = []
    private var undiscoveredServices: [UUID: Int] = [:]
    // One for each device, as BluetoothDevice waits for the answer.
    private var operations: [UUID: Operation] = [:]

    func setCallbacks(_ answered: @escaping WatchiousBluetoothAnswerCallback, _ happened: @escaping WatchiousBluetoothEventCallback) {
        queue.async {
            self.answered = answered
            self.happened = happened
        }
    }

    // MARK: The calls

    func readIsOn(_ token: Int64) {
        queue.async {
            let manager = self.manager ?? CBCentralManager(delegate: self, queue: self.queue, options: [CBCentralManagerOptionShowPowerAlertKey: false])
            self.manager = manager
            // Unknown until Core Bluetooth has told it for the first time.
            if manager.state == .unknown || manager.state == .resetting {
                self.waitingForState.append(token)
            } else {
                self.answer(token, manager.state == .poweredOn ? "1" : "0")
            }
        }
    }

    func startScan(_ services: [CBUUID]) {
        queue.async {
            self.searchedServices = services
            self.scan()
        }
    }

    func stopScan() {
        queue.async {
            self.searchedServices = nil
            self.manager?.stopScan()
        }
    }

    func connect(_ id: String, _ token: Int64) {
        queue.async {
            guard let id = UUID(uuidString: id), let device = self.devices[id] ?? self.manager?.retrievePeripherals(withIdentifiers: [id]).first else {
                self.fail(token, "The watch doesn't know this Bluetooth device.")
                return
            }
            self.devices[id] = device
            self.connecting[id] = token
            device.delegate = self
            self.manager?.connect(device)
        }
    }

    func disconnect(_ id: String) {
        queue.async {
            guard let id = UUID(uuidString: id), let device = self.devices[id] else {
                return
            }
            self.forget(id)
            self.manager?.cancelPeripheralConnection(device)
        }
    }

    func read(_ id: String, _ service: String, _ characteristic: String, _ token: Int64) {
        run(id, service, characteristic, token) { device, characteristic in
            self.operations[device.identifier] = Operation(token: token, characteristic: characteristic, isRead: true)
            device.readValue(for: characteristic)
        }
    }

    func write(_ id: String, _ service: String, _ characteristic: String, _ value: Data, withResponse: Bool, _ token: Int64) {
        run(id, service, characteristic, token) { device, characteristic in
            if withResponse {
                self.operations[device.identifier] = Operation(token: token, characteristic: characteristic)
                device.writeValue(value, for: characteristic, type: .withResponse)
            } else {
                self.operations[device.identifier] = Operation(token: token, characteristic: characteristic, unsent: value)
                if device.canSendWriteWithoutResponse {
                    self.sendUnsent(device)
                }
            }
        }
    }

    func setSubscribed(_ id: String, _ service: String, _ characteristic: String, _ isSubscribed: Bool, _ token: Int64) {
        run(id, service, characteristic, token) { device, characteristic in
            self.operations[device.identifier] = Operation(token: token, characteristic: characteristic)
            device.setNotifyValue(isSubscribed, for: characteristic)
        }
    }

    // MARK: CBCentralManagerDelegate

    func centralManagerDidUpdateState(_ central: CBCentralManager) {
        guard central.state != .unknown, central.state != .resetting else {
            return
        }
        let isOn = central.state == .poweredOn
        waitingForState.forEach { answer($0, isOn ? "1" : "0") }
        waitingForState.removeAll()
        if isOn {
            // Turning Bluetooth off ended them.
            scan()
            for id in connecting.keys {
                devices[id].map { central.connect($0) }
            }
        } else {
            connected.forEach(tellGone)
        }
    }

    func centralManager(_ central: CBCentralManager, didDiscover peripheral: CBPeripheral, advertisementData: [String: Any], rssi: NSNumber) {
        devices[peripheral.identifier] = peripheral
        let services = advertisementData[CBAdvertisementDataServiceUUIDsKey] as? [CBUUID] ?? []
        tell(WatchiousBluetoothEvent(
            device: peripheral.identifier.uuidString,
            name: advertisementData[CBAdvertisementDataLocalNameKey] as? String ?? peripheral.name,
            signal: rssi.intValue,
            services: services.map(wholeId)))
    }

    func centralManager(_ central: CBCentralManager, didConnect peripheral: CBPeripheral) {
        peripheral.discoverServices(nil)
    }

    func centralManager(_ central: CBCentralManager, didFailToConnect peripheral: CBPeripheral, error: (any Error)?) {
        failConnecting(peripheral, error)
    }

    func centralManager(_ central: CBCentralManager, didDisconnectPeripheral peripheral: CBPeripheral, error: (any Error)?) {
        failConnecting(peripheral, error)
        tellGone(peripheral.identifier)
    }

    // MARK: CBPeripheralDelegate

    func peripheral(_ peripheral: CBPeripheral, didDiscoverServices error: (any Error)?) {
        let services = peripheral.services ?? []
        undiscoveredServices[peripheral.identifier] = services.count
        services.forEach { peripheral.discoverCharacteristics(nil, for: $0) }
        endConnecting(peripheral, error)
    }

    func peripheral(_ peripheral: CBPeripheral, didDiscoverCharacteristicsFor service: CBService, error: (any Error)?) {
        undiscoveredServices[peripheral.identifier, default: 1] -= 1
        endConnecting(peripheral, error)
    }

    func peripheral(_ peripheral: CBPeripheral, didUpdateValueFor characteristic: CBCharacteristic, error: (any Error)?) {
        let isAnswer = operations[peripheral.identifier].map { $0.isRead && $0.characteristic == characteristic } ?? false
        if isAnswer {
            endOperation(peripheral, characteristic, error, characteristic.value?.base64EncodedString() ?? "")
        }
        if error == nil, characteristic.isNotifying || !isAnswer {
            tell(WatchiousBluetoothEvent(
                device: peripheral.identifier.uuidString,
                service: characteristic.service.map { wholeId($0.uuid) },
                characteristic: wholeId(characteristic.uuid),
                value: characteristic.value ?? Data()))
        }
    }

    func peripheral(_ peripheral: CBPeripheral, didWriteValueFor characteristic: CBCharacteristic, error: (any Error)?) {
        endOperation(peripheral, characteristic, error)
    }

    func peripheral(_ peripheral: CBPeripheral, didUpdateNotificationStateFor characteristic: CBCharacteristic, error: (any Error)?) {
        endOperation(peripheral, characteristic, error)
    }

    func peripheralIsReady(toSendWriteWithoutResponse peripheral: CBPeripheral) {
        sendUnsent(peripheral)
    }

    // MARK: Helpers

    private func scan() {
        guard let searchedServices, manager?.state == .poweredOn else {
            return
        }
        manager?.scanForPeripherals(withServices: searchedServices.isEmpty ? nil : searchedServices)
    }

    private func run(_ id: String, _ service: String, _ characteristic: String, _ token: Int64, _ start: @escaping @Sendable (CBPeripheral, CBCharacteristic) -> Void) {
        queue.async {
            let device = UUID(uuidString: id).flatMap { self.devices[$0] }
            let found = device?.services?.first { wholeId($0.uuid) == service }?.characteristics?.first { wholeId($0.uuid) == characteristic }
            guard let device, let found, device.state == .connected else {
                self.fail(token, "The connection to the Bluetooth device is gone.")
                return
            }
            start(device, found)
        }
    }

    private func sendUnsent(_ device: CBPeripheral) {
        guard let operation = operations[device.identifier], let unsent = operation.unsent else {
            return
        }
        device.writeValue(unsent, for: operation.characteristic, type: .withoutResponse)
        endOperation(device, operation.characteristic, nil)
    }

    private func endOperation(_ device: CBPeripheral, _ characteristic: CBCharacteristic, _ error: (any Error)?, _ text: String = "") {
        guard let operation = operations[device.identifier], operation.characteristic == characteristic else {
            return
        }
        operations[device.identifier] = nil
        if let error {
            fail(operation.token, error.localizedDescription)
        } else {
            answer(operation.token, text)
        }
    }

    // Once everything that the device has is known, or something failed.
    private func endConnecting(_ device: CBPeripheral, _ error: (any Error)?) {
        guard error == nil else {
            failConnecting(device, error)
            manager?.cancelPeripheralConnection(device)
            return
        }
        guard undiscoveredServices[device.identifier] == 0, let token = connecting.removeValue(forKey: device.identifier) else {
            return
        }
        connected.insert(device.identifier)
        let characteristics = (device.services ?? []).flatMap { service in
            (service.characteristics ?? []).map {
                WatchiousBluetoothConnection.Characteristic(service: wholeId(service.uuid), id: wholeId($0.uuid), properties: $0.properties.rawValue)
            }
        }
        answer(token, encode(WatchiousBluetoothConnection(
            name: device.name,
            longestWrite: device.maximumWriteValueLength(for: .withoutResponse),
            characteristics: characteristics)))
    }

    private func failConnecting(_ device: CBPeripheral, _ error: (any Error)?) {
        if let token = connecting.removeValue(forKey: device.identifier) {
            fail(token, error?.localizedDescription ?? "The Bluetooth device ended the connection.")
        }
    }

    private func forget(_ id: UUID) {
        connecting[id] = nil
        connected.remove(id)
        operations[id] = nil
    }

    private func tellGone(_ id: UUID) {
        if connected.contains(id) {
            forget(id)
            tell(WatchiousBluetoothEvent(device: id.uuidString))
        }
    }

    private func tell(_ event: WatchiousBluetoothEvent) {
        encode(event).withCString { happened?($0) }
    }

    private func answer(_ token: Int64, _ text: String) {
        text.withCString { answered?(token, nil, $0) }
    }

    private func fail(_ token: Int64, _ error: String) {
        error.withCString { answered?(token, $0, nil) }
    }

    private func encode(_ value: some Encodable) -> String {
        (try? JSONEncoder().encode(value)).map { String(decoding: $0, as: UTF8.self) } ?? "{}"
    }
}

// Core Bluetooth writes a standard id as its four digits.
private func wholeId(_ id: CBUUID) -> String {
    let digits = id.data.map { String(format: "%02X", $0) }.joined()
    return id.data.count == 16 ? id.uuidString : String(repeating: "0", count: 8 - digits.count) + digits + "-0000-1000-8000-00805F9B34FB"
}

@_cdecl("watchious_bluetooth_is_supported")
public func watchiousBluetoothIsSupported() -> Int32 {
    #if targetEnvironment(simulator)
    0
    #else
    1
    #endif
}

@_cdecl("watchious_bluetooth_set_callbacks")
public func watchiousBluetoothSetCallbacks(_ answered: @escaping WatchiousBluetoothAnswerCallback, _ happened: @escaping WatchiousBluetoothEventCallback) {
    WatchiousBluetooth.shared.setCallbacks(answered, happened)
}

// Answers "1" or "0".
@_cdecl("watchious_bluetooth_is_on")
public func watchiousBluetoothIsOn(_ token: Int64) {
    WatchiousBluetooth.shared.readIsOn(token)
}

// The ids of the services with spaces between them.
@_cdecl("watchious_bluetooth_start_scan")
public func watchiousBluetoothStartScan(_ services: UnsafePointer<CChar>) {
    WatchiousBluetooth.shared.startScan(String(cString: services).split(separator: " ").map { CBUUID(string: String($0)) })
}

@_cdecl("watchious_bluetooth_stop_scan")
public func watchiousBluetoothStopScan() {
    WatchiousBluetooth.shared.stopScan()
}

// Answers with a WatchiousBluetoothConnection.
@_cdecl("watchious_bluetooth_connect")
public func watchiousBluetoothConnect(_ device: UnsafePointer<CChar>, _ token: Int64) {
    WatchiousBluetooth.shared.connect(String(cString: device), token)
}

@_cdecl("watchious_bluetooth_disconnect")
public func watchiousBluetoothDisconnect(_ device: UnsafePointer<CChar>) {
    WatchiousBluetooth.shared.disconnect(String(cString: device))
}

// Answers with the value in base64.
@_cdecl("watchious_bluetooth_read")
public func watchiousBluetoothRead(_ device: UnsafePointer<CChar>, _ service: UnsafePointer<CChar>, _ characteristic: UnsafePointer<CChar>, _ token: Int64) {
    WatchiousBluetooth.shared.read(String(cString: device), String(cString: service), String(cString: characteristic), token)
}

@_cdecl("watchious_bluetooth_write")
public func watchiousBluetoothWrite(
    _ device: UnsafePointer<CChar>,
    _ service: UnsafePointer<CChar>,
    _ characteristic: UnsafePointer<CChar>,
    _ value: UnsafePointer<UInt8>?,
    _ length: Int32,
    _ withResponse: Int32,
    _ token: Int64
) {
    let value = value.map { Data(bytes: $0, count: Int(length)) } ?? Data()
    WatchiousBluetooth.shared.write(
        String(cString: device), String(cString: service), String(cString: characteristic), value, withResponse: withResponse != 0, token)
}

@_cdecl("watchious_bluetooth_set_subscribed")
public func watchiousBluetoothSetSubscribed(
    _ device: UnsafePointer<CChar>,
    _ service: UnsafePointer<CChar>,
    _ characteristic: UnsafePointer<CChar>,
    _ isSubscribed: Int32,
    _ token: Int64
) {
    WatchiousBluetooth.shared.setSubscribed(
        String(cString: device), String(cString: service), String(cString: characteristic), isSubscribed != 0, token)
}
