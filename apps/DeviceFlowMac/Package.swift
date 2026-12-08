// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "DeviceFlowMac",
    // Minimum: macOS 25 (the oldest of the current release and the two before it, if macOS 27 is current).
    platforms: [.macOS("25.0")],
    products: [
        .executable(name: "DeviceFlowMac", targets: ["DeviceFlowMac"]),
    ],
    targets: [
        .executableTarget(
            name: "DeviceFlowMac",
            path: "Sources/DeviceFlowMac",
            swiftSettings: []
        ),
    ],
    swiftLanguageVersions: [.v5]
)
