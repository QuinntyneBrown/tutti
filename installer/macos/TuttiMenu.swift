// The Tutti menu-bar entry (L2-042): shows whether the local node answers and opens its address.
// Built by installer/macos/install.sh with `swiftc -O TuttiMenu.swift -o tutti-menu`.
// Usage: tutti-menu http://localhost:7700/
import AppKit

final class TuttiMenu: NSObject, NSApplicationDelegate {
    private let address: URL
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    private let status = NSMenuItem(title: "Checking Tutti…", action: nil, keyEquivalent: "")
    private var timer: Timer?

    init(address: URL) {
        self.address = address
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        item.button?.title = "Tutti"
        item.button?.toolTip = "Tutti at \(address.absoluteString)"
        let menu = NSMenu()
        status.isEnabled = false
        menu.addItem(status)
        let url = NSMenuItem(title: address.absoluteString, action: nil, keyEquivalent: "")
        url.isEnabled = false
        menu.addItem(url)
        menu.addItem(.separator())
        menu.addItem(withTitle: "Open Tutti", action: #selector(open), keyEquivalent: "o").target = self
        menu.addItem(withTitle: "Copy Address", action: #selector(copyAddress), keyEquivalent: "c").target = self
        menu.addItem(.separator())
        menu.addItem(withTitle: "Hide Menu-Bar Entry", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        item.menu = menu
        check()
        timer = Timer.scheduledTimer(withTimeInterval: 10, repeats: true) { [weak self] _ in self?.check() }
    }

    /// GET /api/health: any answer means the node is up (L2-054).
    private func check() {
        var request = URLRequest(url: address.appendingPathComponent("api/health"))
        request.timeoutInterval = 3
        URLSession.shared.dataTask(with: request) { [weak self] _, response, _ in
            let up = (response as? HTTPURLResponse) != nil
            DispatchQueue.main.async {
                self?.status.title = up ? "Tutti is running" : "Tutti is not answering"
                self?.item.button?.title = up ? "Tutti" : "Tutti ⚠︎"
            }
        }.resume()
    }

    @objc private func open() {
        NSWorkspace.shared.open(address)
    }

    @objc private func copyAddress() {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(address.absoluteString, forType: .string)
    }
}

let address = URL(string: CommandLine.arguments.dropFirst().first ?? "http://localhost:7700/")!
let app = NSApplication.shared
app.setActivationPolicy(.accessory) // a menu-bar item only: no Dock icon
let delegate = TuttiMenu(address: address)
app.delegate = delegate
app.run()
