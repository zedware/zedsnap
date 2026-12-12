import AppKit
import WebKit

let app = NSApplication.shared
app.setActivationPolicy(.accessory)
let frame = CGRect(x: 110, y: 160, width: 440, height: 400)
let window = NSWindow(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
let web = WKWebView(frame: CGRect(origin: .zero, size: frame.size))
window.contentView = web
let initial = CommandLine.arguments.last == "bottom" ? 640 : (CommandLine.arguments.last == "near" ? 560 : 0)
let rows = (0..<30).map { i in
    "<div style='height:32px;padding-left:\(i * 79 % 130)px'>Message \(i)</div>"
}.joined()
web.loadHTMLString(
    """
    <body style="margin:0;font:18px system-ui">
    <header style="height:40px;background:#ddd">ZedSnap test conversation</header>
    <main style="height:320px;overflow:auto">\(rows)</main>
    <footer style="height:40px;background:#ddd">Write a message</footer>
    <script>document.querySelector('main').scrollTop = \(initial)</script>
    </body>
    """, baseURL: nil)
window.orderFrontRegardless()
print(window.windowNumber)
fflush(stdout)
NSEvent.addLocalMonitorForEvents(matching: .scrollWheel) { event in
    print("wheel", event.scrollingDeltaY)
    DispatchQueue.main.asyncAfter(deadline: .now() + 0.35) {
        web.evaluateJavaScript("document.querySelector('main').scrollTop") { value, _ in
            print("offset", value ?? "?")
            fflush(stdout)
        }
    }
    return event
}
DispatchQueue.main.asyncAfter(deadline: .now() + 40) { exit(0) }
app.run()
