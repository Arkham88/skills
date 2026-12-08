import Foundation

/// An installed printer.
struct PrinterInfo {
    let name: String
    let isDefault: Bool
    let isPaused: Bool
    let jobs: Int
    let detail: String
}

/// A network printer found through Bonjour, not installed yet.
struct NearbyPrinter {
    let name: String
    let uri: String
}

/// Printer control through CUPS, the printing system macOS uses (the same one System Settings uses).
enum PrinterService {
    /// Printer names as CUPS stores them: letters, numbers and underscores only.
    static func cupsName(_ text: String) -> String {
        let allowed = CharacterSet.alphanumerics
        let cleaned = String(text.unicodeScalars.map { allowed.contains($0) ? Character($0) : "_" })
        return cleaned.isEmpty ? "Printer" : cleaned
    }

    /// Every installed printer, the default one first.
    static func installed() -> [PrinterInfo] {
        let defaultOutput = Shell.run("/usr/bin/lpstat", ["-d"]).output
        let defaultName = defaultOutput
            .replacingOccurrences(of: "system default destination:", with: "")
            .trimmingCharacters(in: .whitespacesAndNewlines)

        var jobCounts: [String: Int] = [:]
        for line in Shell.run("/usr/bin/lpstat", ["-o"]).output.split(separator: "\n") {
            // Job lines look like "Office-12  username  1024  date"; the printer is the part before the last dash.
            guard let job = line.split(separator: " ").first, let dash = job.lastIndex(of: "-") else { continue }
            jobCounts[String(job[..<dash]), default: 0] += 1
        }

        var printers: [PrinterInfo] = []
        for line in Shell.run("/usr/bin/lpstat", ["-p"]).output.split(separator: "\n") where line.hasPrefix("printer ") {
            let parts = line.split(separator: " ")
            guard parts.count > 1 else { continue }
            let name = String(parts[1])
            let paused = line.contains("disabled")
            printers.append(PrinterInfo(
                name: name,
                isDefault: name == defaultName,
                isPaused: paused,
                jobs: jobCounts[name] ?? 0,
                detail: paused ? "Paused (click Resume to print)" : "Ready"))
        }
        return printers.sorted { ($0.isDefault ? 0 : 1, $0.name) < ($1.isDefault ? 0 : 1, $1.name) }
    }

    /// Makes this printer the one used by default. Only affects this user's account, so no password is needed.
    static func setDefault(_ name: String) -> String? {
        Shell.run("/usr/bin/lpoptions", ["-d", name]).status == 0
            ? nil
            : "Couldn't set \(name) as the default printer."
    }

    static func setPaused(_ name: String, _ paused: Bool) -> String? {
        let command = paused ? "cupsdisable" : "cupsenable"
        return Shell.runAsAdmin("\(command) \(Shell.quote(name))")
    }

    static func cancelAllJobs(_ name: String) -> String? {
        Shell.runAsAdmin("cancel -a \(Shell.quote(name))")
    }

    static func remove(_ name: String) -> String? {
        Shell.runAsAdmin("lpadmin -x \(Shell.quote(name))")
    }

    static func add(name: String, uri: String) -> String? {
        Shell.runAsAdmin("lpadmin -p \(Shell.quote(cupsName(name))) -E -v \(Shell.quote(uri)) -m everywhere")
    }

    static func printTestPage(_ name: String) -> String? {
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("DeviceFlow-test-page.txt")
        let text = "DeviceFlow test page\n\nIf you can read this, your printer is working.\n"
        do {
            try text.write(to: file, atomically: true, encoding: .utf8)
        } catch {
            return "Couldn't make the test page."
        }
        let result = Shell.run("/usr/bin/lp", ["-d", name, file.path])
        return result.status == 0 ? nil : "Couldn't print the test page. \(result.output)"
    }
}

/// Looks for network printers that announce themselves with Bonjour (IPP printing).
final class NetworkPrinterFinder: NSObject, NetServiceBrowserDelegate, NetServiceDelegate {
    private let browser = NetServiceBrowser()
    private var services: [NetService] = []
    private var found: [String: String] = [:]
    var onChange: (([NearbyPrinter]) -> Void)?

    func start() {
        browser.delegate = self
        browser.searchForServices(ofType: "_ipp._tcp.", inDomain: "local.")
    }

    func stop() {
        browser.stop()
        browser.delegate = nil
        services.removeAll()
        found.removeAll()
    }

    func netServiceBrowser(_ browser: NetServiceBrowser, didFind service: NetService, moreComing: Bool) {
        services.append(service)
        service.delegate = self
        service.resolve(withTimeout: 5)
    }

    func netServiceBrowser(_ browser: NetServiceBrowser, didRemove service: NetService, moreComing: Bool) {
        found[service.name] = nil
        services.removeAll { $0 === service }
        notify()
    }

    func netServiceDidResolveAddress(_ sender: NetService) {
        guard let host = sender.hostName else { return }
        let trimmed = host.hasSuffix(".") ? String(host.dropLast()) : host
        found[sender.name] = "ipp://\(trimmed):\(sender.port)/ipp/print"
        notify()
    }

    private func notify() {
        onChange?(found.map { NearbyPrinter(name: $0.key, uri: $0.value) })
    }
}
