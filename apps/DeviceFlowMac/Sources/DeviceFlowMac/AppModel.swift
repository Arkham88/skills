import AppKit
import Foundation
import Observation
import ServiceManagement

/// Everything the window and the menu bar show, and every action they can take.
/// Used only on the main thread.
@Observable
final class AppModel {
    var devices: [DeviceItem] = []
    var bluetoothOn = false
    var isSearching = false
    var adding: String?
    var message = "Loading…"
    var startAtLogin = SMAppService.mainApp.status == .enabled

    private var btNearby: [NearbyDevice] = []
    private var printerNearby: [NearbyDevice] = []
    private var nicknames: [String: String] =
        (UserDefaults.standard.dictionary(forKey: "nicknames") as? [String: String]) ?? [:]
    private let bluetooth = BluetoothService()
    private let networkPrinters = NetworkPrinterFinder()
    private var timer: Timer?

    /// Devices found nearby that aren't set up yet, connected devices and printers together.
    var nearby: [NearbyDevice] {
        (btNearby + printerNearby).sorted { ($0.kind.rawValue, $0.name) < ($1.kind.rawValue, $1.name) }
    }

    // MARK: - Window lifetime

    /// Called when the window appears. Searches only while the window is open, to save power.
    func windowOpened() {
        Task { await refresh() }
        startSearch()
        networkPrinters.onChange = { [weak self] found in
            guard let self else { return }
            let installed = Set(self.devices.filter { $0.isPrinter }.map { $0.originalName })
            self.printerNearby = found
                .filter { !installed.contains(PrinterService.cupsName($0.name)) }
                .map { printer in
                    let name = PrinterService.cupsName(printer.name)
                    return NearbyDevice(id: "printer:" + name, name: printer.name, kind: .printer,
                                        printerName: name, printerURI: printer.uri)
                }
        }
        networkPrinters.start()
        timer = Timer.scheduledTimer(withTimeInterval: 10, repeats: true) { [weak self] _ in
            Task { await self?.refresh() }
        }
    }

    /// Called when the window closes: stops all searching and background checks.
    func windowClosed() {
        timer?.invalidate()
        timer = nil
        bluetooth.stopDiscovery()
        networkPrinters.stop()
        isSearching = false
        btNearby = []
        printerNearby = []
    }

    func startSearch() {
        isSearching = true
        bluetooth.startDiscovery { [weak self] found, finished in
            guard let self else { return }
            self.btNearby = found
            if finished { self.isSearching = false }
        }
    }

    // MARK: - Reading the current state

    func refresh() async {
        bluetoothOn = BluetoothService.isPowerOn
        let paired = BluetoothService.pairedDevices()
        let printers = await Task.detached { PrinterService.installed() }.value

        var list: [DeviceItem] = []
        for info in paired {
            let item = devices.first { $0.id == info.id }
                ?? DeviceItem(id: info.id, originalName: info.name, kind: info.kind)
            item.isConnected = info.isConnected
            item.bluetooth = info.device
            item.detail = info.isConnected ? "Connected" : "Not connected"
            list.append(item)
        }
        for printer in printers {
            let id = "printer:" + printer.name
            let item = devices.first { $0.id == id }
                ?? DeviceItem(id: id, originalName: printer.name, kind: .printer)
            item.isConnected = !printer.isPaused
            item.isDefault = printer.isDefault
            item.isPaused = printer.isPaused
            item.jobCount = printer.jobs
            item.detail = printer.detail
            list.append(item)
        }
        for item in list {
            item.nickname = nicknames[item.id]
        }
        devices = list.sorted { ($0.kind.rawValue, $0.displayName) < ($1.kind.rawValue, $1.displayName) }
    }

    // MARK: - Actions

    /// Runs one action on a device, shows the result, and refreshes the list.
    private func perform(_ item: DeviceItem, success: String, _ work: @escaping @Sendable () -> String?) async {
        guard !item.isBusy else { return }
        item.isBusy = true
        let error = await Task.detached { work() }.value
        item.isBusy = false
        message = error ?? success
        await refresh()
    }

    func toggleConnection(_ item: DeviceItem) async {
        guard let device = item.bluetooth else { return }
        let connect = !item.isConnected
        let name = item.displayName
        await perform(item, success: connect ? "\(name) is connected." : "\(name) is disconnected.") {
            BluetoothService.setConnected(device, connect)
                ? nil
                : (connect ? "Couldn't connect to \(name). Make sure it's turned on and nearby."
                           : "Couldn't disconnect \(name).")
        }
    }

    func forget(_ item: DeviceItem) async {
        if let device = item.bluetooth {
            let name = item.displayName
            await perform(item, success: "\(name) was removed from this Mac.") {
                BluetoothService.remove(device) ? nil : "macOS can't remove \(name) from DeviceFlow. Open Bluetooth settings and remove it there."
            }
        } else {
            let name = item.originalName
            await perform(item, success: "\(item.displayName) was removed from this Mac.") {
                PrinterService.remove(name)
            }
        }
    }

    func setDefault(_ item: DeviceItem) async {
        let name = item.originalName
        await perform(item, success: "\(item.displayName) is now your default printer.") {
            PrinterService.setDefault(name)
        }
    }

    func togglePause(_ item: DeviceItem) async {
        let name = item.originalName
        let pause = !item.isPaused
        await perform(item, success: pause ? "\(item.displayName) paused." : "\(item.displayName) is printing again.") {
            PrinterService.setPaused(name, pause)
        }
    }

    func cancelJobs(_ item: DeviceItem) async {
        let name = item.originalName
        await perform(item, success: "Documents waiting on \(item.displayName) were cancelled.") {
            PrinterService.cancelAllJobs(name)
        }
    }

    func printTestPage(_ item: DeviceItem) async {
        let name = item.originalName
        await perform(item, success: "Test page sent to \(item.displayName).") {
            PrinterService.printTestPage(name)
        }
    }

    /// Adds a nearby device. Returns the new entry, so the window can offer to name it.
    func add(_ nearby: NearbyDevice) async -> DeviceItem? {
        adding = nearby.id
        defer { adding = nil }

        if let device = nearby.bluetooth {
            let error: String? = await withCheckedContinuation { (continuation: CheckedContinuation<String?, Never>) in
                bluetooth.pair(device) { continuation.resume(returning: $0) }
            }
            if let error {
                message = error
                return nil
            }
            await refresh()
            message = "\(nearby.name) was added."
            return devices.first { $0.id == nearby.id }
        }

        if let printerName = nearby.printerName, let uri = nearby.printerURI {
            let error = await Task.detached { PrinterService.add(name: printerName, uri: uri) }.value
            if let error {
                message = error
                return nil
            }
            await refresh()
            message = "\(nearby.name) was added."
            return devices.first { $0.id == "printer:" + printerName }
        }
        return nil
    }

    /// Saves a name the user chose. An empty name goes back to the device's own name.
    func setNickname(_ item: DeviceItem, _ name: String) {
        let clean = name.trimmingCharacters(in: .whitespacesAndNewlines)
        item.nickname = (clean.isEmpty || clean == item.originalName) ? nil : clean
        if let nickname = item.nickname {
            nicknames[item.id] = nickname
            message = "Renamed to \(nickname)."
        } else {
            nicknames.removeValue(forKey: item.id)
            message = "\(item.originalName) uses its original name again."
        }
        UserDefaults.standard.set(nicknames, forKey: "nicknames")
    }

    func setStartAtLogin(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            message = "Couldn't change the login setting: \(error.localizedDescription)"
        }
        startAtLogin = SMAppService.mainApp.status == .enabled
    }

    func openBluetoothSettings() {
        open("x-apple.systempreferences:com.apple.Bluetooth-Settings.extension")
    }

    func openPrinterSettings() {
        open("x-apple.systempreferences:com.apple.Print-Scan-Settings.extension")
    }

    private func open(_ address: String) {
        if let url = URL(string: address) { NSWorkspace.shared.open(url) }
    }
}
