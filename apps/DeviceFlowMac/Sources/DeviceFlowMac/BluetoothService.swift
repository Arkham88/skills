import AppKit
import Foundation
import IOBluetooth

/// A paired Bluetooth device, as read from macOS.
struct BluetoothInfo {
    let id: String
    let name: String
    let kind: DeviceKind
    let isConnected: Bool
    let device: IOBluetoothDevice
}

/// Talks to macOS Bluetooth through IOBluetooth.
/// macOS doesn't let apps switch Bluetooth on or off, so that stays in System Settings.
final class BluetoothService: NSObject, IOBluetoothDeviceInquiryDelegate, IOBluetoothDevicePairDelegate {
    private var inquiry: IOBluetoothDeviceInquiry?
    private var onFound: (([NearbyDevice], Bool) -> Void)?
    private var found: [NearbyDevice] = []
    private var pairing: IOBluetoothDevicePair?
    private var pairingCompletion: ((String?) -> Void)?

    static var isPowerOn: Bool {
        (IOBluetoothHostController.default()?.powerState ?? 0) != 0
    }

    /// The device's id: "bt:" plus its address, the same format the Windows version uses.
    static func id(for device: IOBluetoothDevice) -> String {
        "bt:" + (device.addressString ?? "UNKNOWN").replacingOccurrences(of: "-", with: "").uppercased()
    }

    /// Works out the device kind from its Bluetooth "class of device" value.
    static func kind(of classOfDevice: UInt32) -> DeviceKind {
        let major = (classOfDevice >> 8) & 0x1F
        let minor = (classOfDevice >> 2) & 0x0F
        switch major {
        case 0x01: return .computer
        case 0x02: return .phone
        case 0x04: return .audio
        case 0x05:
            if minor == 0x01 || minor == 0x02 { return .gamepad }
            if classOfDevice & 0x40 != 0 { return .keyboard }
            if classOfDevice & 0x80 != 0 { return .mouse }
            return .other
        case 0x06: return .printer
        default: return .other
        }
    }

    /// Every paired Bluetooth device, with whether it's connected right now.
    static func pairedDevices() -> [BluetoothInfo] {
        let devices = (IOBluetoothDevice.pairedDevices() as? [IOBluetoothDevice]) ?? []
        return devices.map { device in
            BluetoothInfo(
                id: id(for: device),
                name: device.name ?? device.addressString ?? "Bluetooth device",
                kind: kind(of: device.classOfDevice),
                isConnected: device.isConnected(),
                device: device)
        }
    }

    /// Connects (open the link) or disconnects. The device stays paired either way.
    static func setConnected(_ device: IOBluetoothDevice, _ connect: Bool) -> Bool {
        if connect { return device.openConnection() == 0 }
        return device.closeConnection() == 0
    }

    /// Removes the pairing, so the device has to be added again to be used.
    /// macOS has no public API for removing a pairing, so this returns false and the
    /// caller tells the user to remove the device in Bluetooth settings.
    static func remove(_ device: IOBluetoothDevice) -> Bool {
        false
    }

    // MARK: - Finding nearby devices

    /// Searches for nearby devices in pairing mode. Calls `onChange` with the list so far,
    /// and with `true` once the search has finished.
    func startDiscovery(_ onChange: @escaping ([NearbyDevice], Bool) -> Void) {
        stopDiscovery()
        onFound = onChange
        found = []
        guard BluetoothService.isPowerOn else {
            onChange([], true)
            return
        }
        let search = IOBluetoothDeviceInquiry(delegate: self)
        search?.inquiryLength = 8
        search?.updateNewDeviceNames = true
        inquiry = search
        search?.start()
    }

    func stopDiscovery() {
        inquiry?.stop()
        inquiry?.delegate = nil
        inquiry = nil
        onFound = nil
    }

    func deviceInquiryDeviceFound(_ sender: IOBluetoothDeviceInquiry!, device: IOBluetoothDevice!) {
        guard let device, !device.isPaired(), let name = device.name, !name.isEmpty else { return }
        let id = BluetoothService.id(for: device)
        guard !found.contains(where: { $0.id == id }) else { return }
        found.append(NearbyDevice(
            id: id,
            name: name,
            kind: BluetoothService.kind(of: device.classOfDevice),
            bluetooth: device))
        onFound?(found, false)
    }

    func deviceInquiryComplete(_ sender: IOBluetoothDeviceInquiry!, error: IOReturn, aborted: Bool) {
        onFound?(found, true)
    }

    // MARK: - Pairing

    /// Pairs a nearby device. `completion` gets nil on success, or a message for the user.
    func pair(_ device: IOBluetoothDevice, completion: @escaping (String?) -> Void) {
        let session = IOBluetoothDevicePair(device: device)
        session?.delegate = self
        pairing = session
        pairingCompletion = completion
        let result = session?.start() ?? -1
        if result != 0 {
            finishPairing("Couldn't start adding the device. Make sure it's turned on and in pairing mode.")
        }
    }

    private func finishPairing(_ error: String?) {
        let done = pairingCompletion
        pairingCompletion = nil
        pairing?.delegate = nil
        pairing = nil
        done?(error)
    }

    func devicePairingUserConfirmationRequest(_ sender: IOBluetoothDevicePair!, numericValue: BluetoothNumericValue) {
        let alert = NSAlert()
        alert.messageText = "Check the number"
        alert.informativeText = "Does the device show this number?\n\n\(numericValue)\n\nClick Yes if it matches."
        alert.addButton(withTitle: "Yes")
        alert.addButton(withTitle: "No")
        let confirmed = alert.runModal() == .alertFirstButtonReturn
        _ = sender.replyUserConfirmation(confirmed)
    }

    func devicePairingPINCodeRequest(_ sender: IOBluetoothDevicePair!) {
        // Devices that want a typed PIN are paired once in System Settings instead.
        _ = sender.stop()
        finishPairing("This device asks for a PIN. Add it once in Bluetooth settings, then it will show up under My Devices.")
    }

    func devicePairingFinished(_ sender: Any!, error: IOReturn) {
        finishPairing(error == 0 ? nil : "Couldn't add the device. Make sure it's turned on and in pairing mode.")
    }
}
