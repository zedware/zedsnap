import AppKit
import Carbon.HIToolbox

#if !CAPTURE_TEST
    @MainActor
    final class Tray {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        var registered = [EventHotKeyRef]()
        var shortcuts: [Shortcut] = []
        let defaults = UserDefaults.standard

        struct Shortcut: Codable, Equatable {
            let code: UInt32
            let mods: UInt32
            let name: String
        }

        init() {
            let logo = NSImage(named: "Tray")
            logo?.size = NSSize(width: 18, height: 18)
            item.button?.image = logo
            item.button?.setAccessibilityLabel("ZedSnap")
            var event = EventTypeSpec(
                eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(
                GetApplicationEventTarget(),
                { _, event, _ in
                    var key = EventHotKeyID()
                    guard
                        GetEventParameter(
                            event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                            nil, MemoryLayout<EventHotKeyID>.size, nil, &key) == noErr
                    else { return OSStatus(eventNotHandledErr) }
                    let id = key.id
                    Task { @MainActor in
                        if id == 1 { Capture.start() } else { Capture.tray?.paste() }
                    }
                    return noErr
                }, 1, &event, nil, nil)
            let saved = defaults.data(forKey: "shortcuts").flatMap {
                try? JSONDecoder().decode([Shortcut].self, from: $0)
            }
            shortcuts =
                saved ?? [
                    Shortcut(code: 0, mods: UInt32(cmdKey | shiftKey), name: "⌘⇧A"),
                    Shortcut(code: 35, mods: UInt32(cmdKey | shiftKey), name: "⌘⇧P"),
                ]
            register()
            rebuild()
        }

        func paste() {
            guard !Capture.busy else { return }
            guard
                let image = NSImage(pasteboard: .general)?.cgImage(
                    forProposedRect: nil, context: nil, hints: nil),
                let screen = NSScreen.screens.first(where: { $0.frame.contains(NSEvent.mouseLocation) })
            else {
                warn(tr("TrayNoImage"))
                return
            }
            _ = Pin(image, on: screen)
        }

        func register() {
            registered.forEach { UnregisterEventHotKey($0) }
            registered.removeAll()
            for (i, key) in shortcuts.enumerated() {
                var ref: EventHotKeyRef?
                let id = EventHotKeyID(signature: 0x5a53_4e50, id: UInt32(i + 1))
                if RegisterEventHotKey(key.code, key.mods, id, GetApplicationEventTarget(), 0, &ref) == noErr,
                    let ref
                {
                    registered.append(ref)
                } else {
                    warn(tr("TrayUnavailable").replacingOccurrences(of: "{0}", with: key.name))
                }
            }
        }

        func record(_ index: Int) {
            NSApp.activate(ignoringOtherApps: true)
            let alert = NSAlert()
            alert.messageText = tr(index == 0 ? "TrayCapture" : "TrayPaste")
            alert.informativeText = tr("RecordKey")
            alert.addButton(withTitle: tr("Cancel"))
            var choice: Shortcut?
            registered.forEach { UnregisterEventHotKey($0) }
            registered.removeAll()
            let monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { event in
                if event.keyCode == 53 {
                    NSApp.stopModal()
                    return nil
                }
                var mods: UInt32 = 0
                var name = ""
                for (flag, mask, symbol) in [
                    (NSEvent.ModifierFlags.control, controlKey, "⌃"), (.option, optionKey, "⌥"),
                    (.shift, shiftKey, "⇧"), (.command, cmdKey, "⌘"),
                ] where event.modifierFlags.contains(flag) {
                    mods |= UInt32(mask)
                    name += symbol
                }
                let fn = [122, 120, 99, 118, 96, 97, 98, 100, 101, 109, 103, 111].firstIndex(
                    of: Int(event.keyCode))
                guard fn != nil || mods & UInt32(cmdKey | controlKey | optionKey) != 0 else {
                    NSSound.beep()
                    return nil
                }
                name +=
                    fn.map { "F" + String($0 + 1) } ?? event.charactersIgnoringModifiers?.uppercased() ?? ""
                choice = Shortcut(code: UInt32(event.keyCode), mods: mods, name: name)
                NSApp.stopModal()
                return nil
            }
            alert.runModal()
            if let monitor { NSEvent.removeMonitor(monitor) }
            if let choice {
                let other = shortcuts[1 - index]
                if choice.code == other.code && choice.mods == other.mods {
                    warn(tr("TrayDuplicate"))
                } else {
                    shortcuts[index] = choice
                    defaults.set(try? JSONEncoder().encode(shortcuts), forKey: "shortcuts")
                }
            }
            register()
            rebuild()
        }

        func rebuild() {
            let menu = NSMenu()
            menu.addItem(ActionItem(tr("TrayCapture") + "   " + shortcuts[0].name) { Capture.start() })
            menu.addItem(ActionItem(tr("TrayPaste") + "   " + shortcuts[1].name) { self.paste() })
            menu.addItem(ActionItem(tr("PinCloseAll")) { for pin in Pin.openPins { pin.closePin() } })
            menu.addItem(.separator())
            let keys = NSMenu()
            menu.addItem(withTitle: tr("TrayKeys"), action: nil, keyEquivalent: "").submenu = keys
            for i in 0...1 {
                keys.addItem(
                    ActionItem(tr(i == 0 ? "TrayCapture" : "TrayPaste") + "   " + shortcuts[i].name) {
                        self.record(i)
                    })
            }
            let language = NSMenu()
            menu.addItem(withTitle: tr("TrayLanguage"), action: nil, keyEquivalent: "").submenu = language
            for (id, name) in [
                ("", tr("TraySystemLanguage")), ("en", "English"), ("zh", "简体中文"), ("zh-Hant", "繁體中文"),
                ("ja", "日本語"),
            ] {
                language.addItem(
                    ActionItem(name, checked: (defaults.string(forKey: "language") ?? "") == id) {
                        self.defaults.set(id.isEmpty ? nil : id, forKey: "language")
                        Strings.load(id.isEmpty ? nil : id)
                        self.rebuild()
                    })
            }
            menu.addItem(.separator())
            menu.addItem(ActionItem(tr("TrayExit")) { NSApp.terminate(nil) })
            item.menu = menu
        }
    }
#endif
