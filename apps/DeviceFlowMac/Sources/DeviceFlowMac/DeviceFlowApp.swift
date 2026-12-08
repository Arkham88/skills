import SwiftUI

@main
struct DeviceFlowApp: App {
    @State private var model = AppModel()

    var body: some Scene {
        Window("DeviceFlow", id: "main") {
            MainView()
                .environment(model)
        }
        .defaultSize(width: 620, height: 860)

        // The menu bar icon: the Loop symbol, with a version for when Bluetooth is off.
        MenuBarExtra {
            TrayMenu()
                .environment(model)
        } label: {
            Image(systemName: model.bluetoothOn ? "infinity" : "infinity.circle")
        }
    }
}
