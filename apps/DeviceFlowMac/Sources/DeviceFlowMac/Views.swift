import SwiftUI

// MARK: - Main window

struct MainView: View {
    @Environment(AppModel.self) private var model
    @State private var renaming: DeviceItem?
    @State private var newlyAdded: DeviceItem?
    @State private var forgetting: DeviceItem?

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 28) {
                header
                bluetoothCard
                mySection
                otherSection
                Text("Good to know: closing this window doesn't disconnect anything. The DeviceFlow icon stays in the menu bar; click it for quick controls.")
                    .foregroundStyle(.secondary)
                    .padding(14)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(.quaternary, in: RoundedRectangle(cornerRadius: 10))
            }
            .padding(24)
        }
        .frame(minWidth: 560, minHeight: 640)
        .safeAreaInset(edge: .bottom) {
            Text(model.message)
                .font(.callout)
                .foregroundStyle(.secondary)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 24)
                .padding(.vertical, 10)
                .background(.bar)
        }
        .sheet(item: $renaming) { item in
            NameSheet(item: item, isNew: false)
        }
        .sheet(item: $newlyAdded) { item in
            NameSheet(item: item, isNew: true)
        }
        .confirmationDialog(
            "Forget this device?",
            isPresented: .init(get: { forgetting != nil }, set: { if !$0 { forgetting = nil } }),
            titleVisibility: .visible,
            presenting: forgetting
        ) { item in
            Button("Forget", role: .destructive) { Task { await model.forget(item) } }
            Button("Cancel", role: .cancel) {}
        } message: { item in
            Text("\(item.displayName) will be removed from this Mac. To use it again, find it under Other Devices and click Add.")
        }
        .onAppear { model.windowOpened() }
        .onDisappear { model.windowClosed() }
    }

    private var header: some View {
        HStack(alignment: .top) {
            VStack(alignment: .leading, spacing: 4) {
                Text("DeviceFlow").font(.largeTitle.weight(.semibold))
                Text("Your Bluetooth devices and printers, one click away.")
                    .foregroundStyle(.secondary)
            }
            Spacer()
            Button {
                Task {
                    await model.refresh()
                    model.startSearch()
                }
            } label: {
                Label("Refresh", systemImage: "arrow.clockwise")
            }
        }
    }

    private var bluetoothCard: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 14) {
                Image(systemName: "bluetooth")
                    .font(.title2)
                    .frame(width: 36)
                    .foregroundStyle(.tint)
                Text("Bluetooth").font(.title3.weight(.semibold))
                Spacer()
                Text(model.bluetoothOn ? "On" : "Off")
                    .font(.headline)
                    .foregroundStyle(model.bluetoothOn ? Color.green : Color.orange)
                Button("Open Bluetooth settings") { model.openBluetoothSettings() }
            }
            if !model.bluetoothOn {
                Text("Bluetooth is off, so your devices can't connect. macOS doesn't let apps switch it on, so turn it on in Bluetooth settings.")
                    .foregroundStyle(.secondary)
            }
        }
        .padding(16)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12))
    }

    private var mySection: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("My Devices").font(.title2.weight(.semibold))
            HStack(spacing: 18) {
                Label("Connected", systemImage: "checkmark.circle.fill").foregroundStyle(.green)
                Label("Not connected", systemImage: "circle").foregroundStyle(.secondary)
            }
            .font(.callout)
            if model.devices.isEmpty {
                Text("No devices yet. Devices you add from Other Devices will appear here.")
                    .foregroundStyle(.secondary)
            }
            ForEach(DeviceKind.allCases, id: \.self) { kind in
                let items = model.devices.filter { $0.kind == kind }
                if !items.isEmpty {
                    Label(kind.label, systemImage: kind.symbol)
                        .font(.headline)
                        .foregroundStyle(.secondary)
                        .padding(.top, 6)
                    ForEach(items) { item in
                        DeviceRow(item: item,
                                  onRename: { renaming = item },
                                  onForget: { forgetting = item })
                    }
                }
            }
        }
    }

    private var otherSection: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("Other Devices").font(.title2.weight(.semibold))
                if model.isSearching {
                    ProgressView().controlSize(.small)
                }
                Spacer()
                Button("Search again") { model.startSearch() }
            }
            Text("New devices near this Mac. To add one, turn it on and put it in pairing mode (usually by holding its power or Bluetooth button until a light flashes). When it appears here, click Add.")
                .foregroundStyle(.secondary)
            if model.nearby.isEmpty {
                Text(model.isSearching
                     ? "Looking for devices nearby…"
                     : "Nothing new found. Turn the device on, put it in pairing mode, then click Search again.")
                    .foregroundStyle(.secondary)
            }
            ForEach(model.nearby) { device in
                NearbyRow(device: device, onAdded: { newlyAdded = $0 })
            }
            Button("Can't see your device? Open Bluetooth settings") { model.openBluetoothSettings() }
                .buttonStyle(.link)
        }
    }
}

// MARK: - One device in My Devices

struct DeviceRow: View {
    @Environment(AppModel.self) private var model
    let item: DeviceItem
    var onRename: () -> Void
    var onForget: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 14) {
                Image(systemName: item.isConnected ? "checkmark.circle.fill" : "circle")
                    .font(.title)
                    .foregroundStyle(item.isConnected ? Color.green : Color.secondary)
                    .help(item.isConnected ? "Connected" : "Not connected")
                Image(systemName: item.kind.symbol)
                    .font(.title2)
                    .frame(width: 36)
                    .foregroundStyle(.tint)
                VStack(alignment: .leading, spacing: 3) {
                    Button(action: onRename) {
                        HStack(spacing: 6) {
                            Text(item.displayName).font(.headline)
                            Image(systemName: "pencil")
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                    .buttonStyle(.plain)
                    .help("Click to give it a different name")
                    Text(item.detail)
                        .foregroundStyle(item.isPrinter && item.isPaused ? Color.orange : Color.secondary)
                }
                Spacer()
                if !item.isPrinter {
                    bluetoothButtons
                }
            }
            if item.isPrinter {
                printerButtons
            }
        }
        .padding(16)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12))
        .disabled(item.isBusy)
    }

    @ViewBuilder
    private var bluetoothButtons: some View {
        HStack(spacing: 8) {
            if item.isConnected {
                Button("Disconnect") { Task { await model.toggleConnection(item) } }
                    .buttonStyle(.bordered)
            } else {
                Button("Connect") { Task { await model.toggleConnection(item) } }
                    .buttonStyle(.borderedProminent)
            }
            Button("Forget", action: onForget)
                .buttonStyle(.bordered)
        }
    }

    @ViewBuilder
    private var printerButtons: some View {
        HStack(spacing: 8) {
            if !item.isDefault {
                Button("Set default") { Task { await model.setDefault(item) } }
                    .buttonStyle(.borderedProminent)
            }
            if item.isPaused {
                Button("Resume") { Task { await model.togglePause(item) } }
                    .buttonStyle(.borderedProminent)
            } else {
                Button("Pause") { Task { await model.togglePause(item) } }
                    .buttonStyle(.bordered)
            }
            Button("Forget", action: onForget)
                .buttonStyle(.bordered)
            Menu("More") {
                Button("See what's printing") { model.openPrinterSettings() }
                Button("Cancel documents waiting to print") { Task { await model.cancelJobs(item) } }
                Button("Print a test page") { Task { await model.printTestPage(item) } }
            }
            .fixedSize()
        }
    }
}

// MARK: - One device in Other Devices

struct NearbyRow: View {
    @Environment(AppModel.self) private var model
    let device: NearbyDevice
    var onAdded: (DeviceItem) -> Void

    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: device.kind.symbol)
                .font(.title2)
                .frame(width: 36)
                .foregroundStyle(.tint)
            VStack(alignment: .leading, spacing: 3) {
                Text(device.name).font(.headline)
                Text(device.kind.label).foregroundStyle(.secondary)
            }
            Spacer()
            if model.adding == device.id {
                ProgressView().controlSize(.small)
            } else {
                Button("Add") {
                    Task {
                        if let item = await model.add(device) {
                            onAdded(item)
                        }
                    }
                }
                .buttonStyle(.borderedProminent)
            }
        }
        .padding(16)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12))
    }
}

// MARK: - "Now connected" and renaming

/// After adding a device: a big green check and "Now connected", with an optional name.
/// Also used on its own to rename a device.
struct NameSheet: View {
    @Environment(AppModel.self) private var model
    @Environment(\.dismiss) private var dismiss
    let item: DeviceItem
    let isNew: Bool
    @State private var name = ""

    var body: some View {
        VStack(spacing: 18) {
            if isNew {
                Image(systemName: "checkmark.circle.fill")
                    .resizable()
                    .frame(width: 84, height: 84)
                    .foregroundStyle(.green)
                Text("Now connected").font(.title.weight(.semibold))
                Text(item.originalName).font(.title3)
                Text("Would you like to give it a name you'll remember?")
                    .font(.headline)
            } else {
                Text("Rename device").font(.title2.weight(.semibold))
            }
            TextField("Name", text: $name)
                .textFieldStyle(.roundedBorder)
                .font(.title3)
                .onSubmit(save)
            Text("For example: \"Grandma's headphones\" or \"Kitchen printer\".")
                .foregroundStyle(.secondary)
            HStack {
                Button(isNew ? "Skip" : "Cancel") { dismiss() }
                    .keyboardShortcut(.cancelAction)
                Spacer()
                Button(isNew ? "Save name" : "Save", action: save)
                    .buttonStyle(.borderedProminent)
                    .keyboardShortcut(.defaultAction)
            }
            if isNew {
                Text("You can rename it any time by clicking its name in DeviceFlow.")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
        .padding(28)
        .frame(width: 440)
        .onAppear { name = item.nickname ?? "" }
    }

    private func save() {
        model.setNickname(item, name)
        dismiss()
    }
}

// MARK: - Menu bar menu

struct TrayMenu: View {
    @Environment(AppModel.self) private var model
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        Button("Open DeviceFlow") {
            openWindow(id: "main")
            NSApp.activate(ignoringOtherApps: true)
        }
        .task { await model.refresh() }

        Divider()
        Text(model.bluetoothOn ? "Bluetooth is on" : "Bluetooth is off")

        // Connected devices first, then the rest, like the window.
        ForEach(model.devices.filter { !$0.isPrinter && $0.isConnected }) { item in
            deviceButton(item)
        }
        ForEach(model.devices.filter { !$0.isPrinter && !$0.isConnected }) { item in
            deviceButton(item)
        }

        if model.devices.contains(where: { $0.isPrinter }) {
            Divider()
            Menu("Default printer") {
                ForEach(model.devices.filter { $0.isPrinter }) { printer in
                    Button {
                        Task { await model.setDefault(printer) }
                    } label: {
                        Label(printer.displayName, systemImage: printer.isDefault ? "checkmark" : "printer")
                    }
                }
            }
        }

        Divider()
        Toggle("Start DeviceFlow at login", isOn: Binding(
            get: { model.startAtLogin },
            set: { model.setStartAtLogin($0) }))
        Button("Quit DeviceFlow") { NSApp.terminate(nil) }
            .keyboardShortcut("q")
    }

    private func deviceButton(_ item: DeviceItem) -> some View {
        Button {
            Task { await model.toggleConnection(item) }
        } label: {
            Label("\(item.displayName) — \(item.isConnected ? "Connected" : "Not connected")",
                  systemImage: item.isConnected ? "checkmark.circle.fill" : "circle")
        }
        .disabled(item.bluetooth == nil || item.isBusy)
    }
}
