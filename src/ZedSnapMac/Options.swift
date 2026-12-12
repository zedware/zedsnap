import AppKit

struct Options {
    var args = Array(CommandLine.arguments.dropFirst())
    func value(_ key: String) -> String? {
        args.last { $0.hasPrefix("--" + key + "=") }.map { String($0.dropFirst(key.count + 3)) }
    }
    var mode: String { value("capture-mode") ?? "screenshot" }
    var delay: Int { min(10000, max(0, Int(value("delay") ?? "") ?? (resident ? 0 : 1500))) }
    var resident: Bool {
        let flags = args.filter { $0.hasPrefix("--") }
        return flags.isEmpty
            || (flags.contains("--tray") && flags.allSatisfy { $0 == "--tray" || $0.hasPrefix("--locale=") })
    }
    var ocr: URL? {
        guard let path = value("ocr-output"), path.hasPrefix("/"), path.lowercased().hasSuffix(".png") else {
            return nil
        }
        return URL(fileURLWithPath: path)
    }
}

let options = Options()

@MainActor
enum Strings {
    static var values = [String: String]()
    static func load(_ requested: String?) {
        let lang = (requested ?? Locale.preferredLanguages.first ?? "en").lowercased()
        let suffix =
            lang.hasPrefix("ja")
            ? ".ja"
            : lang.hasPrefix("zh")
                ? (lang.contains("hant") || lang.contains("tw") || lang.contains("hk") ? ".zh-Hant" : ".zh")
                : ""
        let extra = [
            "": [
                "Press a modified key or a function key. Esc cancels.",
                "Automatic scrolling needs Accessibility access.",
                "Allow screen recording in System Settings → Privacy & Security, then reopen ZedSnap.",
                "No connected display was available.",
            ],
            ".ja": [
                "修飾キーと他のキー、またはファンクションキーを押します。Escでキャンセル。", "自動スクロールにはアクセシビリティの許可が必要です。",
                "システム設定のプライバシーとセキュリティで画面収録を許可してから、ZedSnapを再起動してください。", "使用可能なディスプレイがありません。",
            ],
            ".zh": [
                "请按组合键或功能键，按 Esc 取消。", "自动滚动需要辅助功能权限。", "请在系统设置的隐私与安全性中允许录屏，然后重新打开 ZedSnap。", "没有可用的显示器。",
            ],
            ".zh-Hant": [
                "請按組合鍵或功能鍵，按 Esc 取消。", "自動捲動需要輔助使用權限。", "請在系統設定的隱私權與安全性中允許螢幕錄製，然後重新開啟 ZedSnap。", "沒有可用的顯示器。",
            ],
        ]
        values = Dictionary(
            uniqueKeysWithValues: zip(
                ["RecordKey", "Accessibility", "Permission", "NoDisplay"], extra[suffix]!))
        for ending in Set(["", suffix]).sorted() {
            guard let url = Bundle.main.url(forResource: "Strings" + ending, withExtension: "resx"),
                let doc = try? XMLDocument(contentsOf: url), let root = doc.rootElement()
            else { continue }
            for element in root.elements(forName: "data") {
                if let key = element.attribute(forName: "name")?.stringValue,
                    let value = element.elements(forName: "value").first?.stringValue
                {
                    values[key] = value
                }
            }
        }
    }
}
@MainActor func tr(_ key: String) -> String { Strings.values[key] ?? key }

@MainActor
final class ActionItem: NSMenuItem {
    let run: () -> Void
    init(_ title: String, checked: Bool = false, run: @escaping () -> Void) {
        self.run = run
        super.init(title: title, action: #selector(fire), keyEquivalent: "")
        target = self
        if checked { state = .on }
    }
    required init(coder: NSCoder) { fatalError() }
    @objc func fire() { run() }
}
