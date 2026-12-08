import Foundation

/// Runs command-line tools. Printers are managed through the same CUPS tools that System Settings uses.
enum Shell {
    struct CommandResult {
        let status: Int32
        let output: String
    }

    /// Runs a tool as the current user and returns its output.
    static func run(_ path: String, _ arguments: [String]) -> CommandResult {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: path)
        process.arguments = arguments
        let pipe = Pipe()
        process.standardOutput = pipe
        process.standardError = pipe
        do {
            try process.run()
        } catch {
            return CommandResult(status: -1, output: error.localizedDescription)
        }
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        process.waitUntilExit()
        let text = String(decoding: data, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        return CommandResult(status: process.terminationStatus, output: text)
    }

    /// Runs a shell command with administrator rights, using the standard macOS password prompt.
    /// Returns nil on success, or a message to show the user.
    static func runAsAdmin(_ command: String) -> String? {
        let escaped = command
            .replacingOccurrences(of: "\\", with: "\\\\")
            .replacingOccurrences(of: "\"", with: "\\\"")
        let script = "do shell script \"\(escaped)\" with administrator privileges"
        let result = run("/usr/bin/osascript", ["-e", script])
        if result.status == 0 { return nil }
        if result.output.contains("-128") {
            return "Nothing was changed, because the password prompt was cancelled."
        }
        return "macOS couldn't make the change. \(result.output)"
    }

    /// Quotes a value for a shell command.
    static func quote(_ text: String) -> String {
        "'" + text.replacingOccurrences(of: "'", with: "'\\''") + "'"
    }
}
