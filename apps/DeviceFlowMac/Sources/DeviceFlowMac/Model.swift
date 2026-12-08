import Foundation
import IOBluetooth
import Observation

/// The kind of device, used to group devices and to choose the icon.
enum DeviceKind: Int, CaseIterable {
    case audio, keyboard, mouse, gamepad, phone, printer, computer, other

    var label: String {
        switch self {
        case .audio: return "Headphones & speakers"
        case .keyboard: return "Keyboards"
        case .mouse: return "Mice"
        case .gamepad: return "Game controllers"
        case .phone: return "Phones"
        case .printer: return "Printers"
        case .computer: return "Computers"
        case .other: return "Other devices"
        }
    }

    /// SF Symbol shown for this kind.
    var symbol: String {
        switch self {
        case .audio: return "headphones"
        case .keyboard: return "keyboard"
        case .mouse: return "computermouse"
        case .gamepad: return "gamecontroller"
        case .phone: return "iphone"
        case .printer: return "printer"
        case .computer: return "desktopcomputer"
        case .other: return "dot.radiowaves.left.and.right"
        }
    }
}

/// A device set up on this Mac: a Bluetooth device or an installed printer.
@Observable
final class DeviceItem: Identifiable {
    let id: String
    let originalName: String
    let kind: DeviceKind
    var isConnected = false
    var nickname: String?
    var detail = ""
    var isBusy = false
    var isDefault = false
    var isPaused = false
    var jobCount = 0
    /// The Bluetooth device, for devices that are Bluetooth.
    var bluetooth: IOBluetoothDevice?

    init(id: String, originalName: String, kind: DeviceKind) {
        self.id = id
        self.originalName = originalName
        self.kind = kind
    }

    var displayName: String { nickname ?? originalName }
    var isPrinter: Bool { kind == .printer }
}

/// A device nearby that isn't set up yet (shown under Other Devices).
struct NearbyDevice: Identifiable {
    let id: String
    let name: String
    let kind: DeviceKind
    var bluetooth: IOBluetoothDevice? = nil
    var printerName: String? = nil
    var printerURI: String? = nil
}
