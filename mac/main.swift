// Tankful for macOS: a small glass widget at the top of the screen (by the notch)
// or as a strip on the left or right edge. Same features as the Windows widget.
import AppKit
import SwiftUI
import ServiceManagement

let appNames = ["Claude", "Codex", "Antigravity"]
let appIcons = ["claude", "PapiCodex", "antigravity"]

// MARK: - State

final class Model: ObservableObject {
    static let shared = Model()
    let d = UserDefaults.standard

    @Published var data: [Reading?] = [nil, nil, nil]
    @Published var loading: [Bool] = [false, false, false]
    @Published var updated: Date? = nil
    @Published var present: [Bool] = [true, true, true]
    @Published var expanded = false { didSet { Widget.shared.relayout() } }
    @Published var compare = false { didSet { Widget.shared.relayout() } }
    @Published var dragging = false
    @Published var sel: Int { didSet { d.set(sel, forKey: "sel") } }
    @Published var pinned = false
    @Published var hidden: [Bool] { didSet { d.set(hidden, forKey: "hidden"); fixSel(); Widget.shared.relayout() } }
    @Published var place: Int { didSet { d.set(place, forKey: "place"); Widget.shared.relayout() } }   // 0 top, 1 left, 2 right
    @Published var icons: Bool { didSet { d.set(icons, forKey: "icons"); Widget.shared.relayout() } }
    @Published var light: Bool { didSet { d.set(light, forKey: "light"); Widget.shared.applyTheme() } }
    @Published var showUsed: Bool { didSet { d.set(showUsed, forKey: "used") } }
    var topOffset: Double { didSet { d.set(topOffset, forKey: "topOffset") } }
    var sideY: Double { didSet { d.set(sideY, forKey: "sideY") } }
    var screenID: Int { didSet { d.set(screenID, forKey: "screen") } }

    init() {
        sel = d.integer(forKey: "sel")
        hidden = (d.array(forKey: "hidden") as? [Bool]) ?? [false, false, false]
        place = d.integer(forKey: "place")
        icons = d.bool(forKey: "icons")
        light = d.bool(forKey: "light")
        showUsed = d.bool(forKey: "used")
        topOffset = d.double(forKey: "topOffset")
        sideY = d.object(forKey: "sideY") as? Double ?? 120
        screenID = d.integer(forKey: "screen")
        if hidden.count != 3 { hidden = [false, false, false] }
    }

    // Apps that aren't installed are hidden; if none are installed, show all with sign-in hints.
    var visible: [Int] {
        let v = (0..<3).filter { !hidden[$0] && present[$0] }
        if !v.isEmpty { return v }
        let h = (0..<3).filter { !hidden[$0] }
        return h.isEmpty ? [0] : h
    }
    func fixSel() { if !visible.contains(sel) { sel = visible.first ?? 0 } }

    func refresh(_ only: Int? = nil) {
        for n in 0..<3 where only == nil || only == n {
            if loading[n] { continue }
            loading[n] = true
            DispatchQueue.global(qos: .utility).async {
                let inst = Readers.installed(n)
                let r = inst ? Readers.read(n) : Reading()
                DispatchQueue.main.async {
                    let changed = self.present[n] != inst
                    self.present[n] = inst
                    // Keep the last good numbers if a read comes back empty.
                    if r.rows[0] != nil || r.rows[1] != nil || self.data[n] == nil { self.data[n] = r }
                    else if let p = r.plan { self.data[n]?.plan = p }
                    self.loading[n] = false
                    self.updated = Date()
                    if changed { self.fixSel(); Widget.shared.relayout() }
                }
            }
        }
    }
    func left(_ n: Int, _ i: Int) -> Int? { data[n]?.rows[i]?.left }
    func shown(_ n: Int, _ i: Int) -> Int? { guard let l = left(n, i) else { return nil }; return showUsed ? 100 - l : l }
}

// MARK: - Look

struct Theme {
    let light: Bool
    var text: Color { light ? Color(white: 0.08) : .white }
    var sub: Color { light ? Color(white: 0.35) : Color(white: 0.72) }
    var faint: Color { light ? Color.black.opacity(0.08) : Color.white.opacity(0.10) }
    var card: Color { light ? Color.white.opacity(0.55) : Color.white.opacity(0.06) }
    var stroke: Color { light ? Color.black.opacity(0.10) : Color.white.opacity(0.16) }
}

func accent(_ n: Int, _ light: Bool) -> AnyShapeStyle {
    switch n {
    case 0: return AnyShapeStyle(Color(red: 1, green: 0.533, blue: 0.239))
    case 1: return AnyShapeStyle(light ? Color(white: 0.1) : Color.white)
    default:
        return AnyShapeStyle(AngularGradient(colors: [
            Color(hex: 0x328AFF), Color(hex: 0x69B680), Color(hex: 0xCFB934), Color(hex: 0xF69028),
            Color(hex: 0xEE583F), Color(hex: 0xC06278), Color(hex: 0x777ED4), Color(hex: 0x328AFF)], center: .center))
    }
}
extension Color {
    init(hex: UInt32) { self.init(red: Double((hex >> 16) & 255) / 255, green: Double((hex >> 8) & 255) / 255, blue: Double(hex & 255) / 255) }
}

func appImage(_ n: Int) -> NSImage {
    Bundle.main.image(forResource: appIcons[n]) ?? NSImage(systemSymbolName: "circle", accessibilityDescription: nil)!
}

struct AppIcon: View {
    let n: Int; let size: CGFloat
    @EnvironmentObject var m: Model
    var body: some View {
        Image(nsImage: appImage(n)).resizable().interpolation(.high).aspectRatio(contentMode: .fit)
            .frame(width: size, height: size)
            .colorMultiply(n == 1 && m.light ? .black : .white)
    }
}

struct Ring: View {
    let n: Int; let value: Int?; let size: CGFloat
    @EnvironmentObject var m: Model
    var body: some View {
        ZStack {
            Circle().stroke(Theme(light: m.light).faint, lineWidth: size * 0.11)
            Circle().trim(from: 0, to: CGFloat(value ?? 0) / 100)
                .stroke(accent(n, m.light), style: StrokeStyle(lineWidth: size * 0.11, lineCap: .round))
                .rotationEffect(.degrees(-90))
            AppIcon(n: n, size: size * 0.58)
        }
        .frame(width: size, height: size)
        .animation(.easeOut(duration: 0.5), value: value)
    }
}

struct Glass: ViewModifier {
    let radius: CGFloat
    @EnvironmentObject var m: Model
    func body(content: Content) -> some View {
        content
            .background(VisualEffect().clipShape(RoundedRectangle(cornerRadius: radius, style: .continuous)))
            .background(RoundedRectangle(cornerRadius: radius, style: .continuous).fill(m.light ? Color.white.opacity(0.45) : Color.black.opacity(0.35)))
            .overlay(RoundedRectangle(cornerRadius: radius, style: .continuous).stroke(Theme(light: m.light).stroke, lineWidth: 1))
            .clipShape(RoundedRectangle(cornerRadius: radius, style: .continuous))
            .shadow(color: .black.opacity(m.light ? 0.18 : 0.45), radius: 14, y: 6)
    }
}
extension View { func glass(_ r: CGFloat) -> some View { modifier(Glass(radius: r)) } }

struct VisualEffect: NSViewRepresentable {
    func makeNSView(context: Context) -> NSVisualEffectView {
        let v = NSVisualEffectView(); v.material = .hudWindow; v.blendingMode = .behindWindow; v.state = .active; return v
    }
    func updateNSView(_ v: NSVisualEffectView, context: Context) {}
}

// MARK: - Sizes (shared by the views and the window)

enum Size {
    static let pill: CGFloat = 84, pillIcons: CGFloat = 42, barH: CGFloat = 40
    static let cardW: CGFloat = 340, gap: CGFloat = 8, pad: CGFloat = 14
    static func pillW(_ icons: Bool) -> CGFloat { icons ? pillIcons : pill }
    static func cardH(_ m: Model) -> CGFloat { m.compare ? 96 + CGFloat(m.visible.count) * 54 : 196 }
    static func stripW(_ m: Model) -> CGFloat { m.icons ? 50 : 92 }
    static func stripH(_ m: Model) -> CGFloat { CGFloat(m.visible.count) * 40 + 12 }
    static func barW(_ m: Model) -> CGFloat { CGFloat(m.visible.count) * pill + 12 }
    // The window is just big enough for what is showing, so it never blocks clicks elsewhere.
    static func window(_ m: Model) -> CGSize {
        let open = m.expanded && !m.dragging
        if m.place == 0 {
            let w = max(barW(m), open ? cardW : 0) + pad * 2
            return CGSize(width: w, height: barH + (open ? gap + cardH(m) : 0) + pad * 2)
        }
        let w = stripW(m) + (open ? gap + 10 + cardW : 0) + pad * 2
        return CGSize(width: w, height: max(stripH(m), open ? cardH(m) : 0) + pad * 2)
    }
}

// MARK: - Views

struct Root: View {
    @EnvironmentObject var m: Model
    var body: some View {
        Group {
            if m.place == 0 {
                VStack(spacing: Size.gap) {
                    Bar()
                    if m.expanded && !m.dragging { Card().transition(.opacity.combined(with: .scale(scale: 0.97, anchor: .top))) }
                    Spacer(minLength: 0)
                }
            } else {
                HStack(alignment: .top, spacing: Size.gap + 10) {
                    if m.place == 2 { Spacer(minLength: 0); if m.expanded && !m.dragging { Card() } }
                    Strip()
                    if m.place == 1 { if m.expanded && !m.dragging { Card() }; Spacer(minLength: 0) }
                }
            }
        }
        .padding(Size.pad)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .environment(\.colorScheme, m.light ? .light : .dark)
        .onHover { Widget.shared.hover($0) }
    }
}

struct Pill: View {
    let n: Int; let vertical: Bool
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light)
        HStack(spacing: 6) {
            Ring(n: n, value: m.shown(n, 0), size: 26)
            if !(vertical && m.icons) {
                Text(m.shown(n, 0).map { "\($0)%" } ?? "—")
                    .font(.system(size: 13, weight: .semibold, design: .rounded)).monospacedDigit()
                    .foregroundColor(t.text)
                    .frame(minWidth: 38, alignment: .leading)
            }
        }
        .padding(.vertical, 3).padding(.leading, 3).padding(.trailing, vertical && m.icons ? 3 : 8)
        .background(Capsule().fill(m.sel == n && m.expanded ? t.faint : .clear))
        .contentShape(Capsule())
        .onHover { if $0 && !m.dragging { m.sel = n; m.compare = false; Widget.shared.open() } }
        .onTapGesture { m.sel = n; m.compare = false; m.pinned.toggle(); if m.pinned { Widget.shared.open() } }
    }
}

struct Bar: View {
    @EnvironmentObject var m: Model
    var body: some View {
        HStack(spacing: 0) { ForEach(m.visible, id: \.self) { Pill(n: $0, vertical: false).frame(width: Size.pill) } }
            .padding(.horizontal, 6).frame(height: Size.barH)
            .glass(Size.barH / 2)
            .gesture(Widget.shared.dragGesture())
    }
}

struct Strip: View {
    @EnvironmentObject var m: Model
    var body: some View {
        VStack(spacing: 0) { ForEach(m.visible, id: \.self) { Pill(n: $0, vertical: true).frame(height: 40) } }
            .padding(6).frame(width: Size.stripW(m), height: Size.stripH(m))
            .glass(m.icons ? 25 : 20)
            .gesture(Widget.shared.dragGesture())
    }
}

func resetText(_ r: Double) -> String {
    let s = Int(r - Date().timeIntervalSince1970)
    if r == 0 || s <= 0 { return "Reset time unknown" }
    let d = s / 86400, h = (s % 86400) / 3600, mi = (s % 3600) / 60
    return d > 0 ? "Resets in \(d)d \(h)h" : h > 0 ? "Resets in \(h)h \(mi)m" : "Resets in \(mi)m"
}
func signInHint(_ n: Int) -> String {
    switch n {
    case 0: return "Install Claude Code and sign in to see your limits."
    case 1: return "Install Codex and sign in to see your limits."
    default: return "Install Antigravity's agy and sign in to see your limits."
    }
}

struct Card: View {
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light)
        VStack(alignment: .leading, spacing: 10) {
            if m.compare { CompareView() } else { Detail(n: m.sel) }
            HStack(spacing: 12) {
                Button { m.compare.toggle() } label: {
                    Label(m.compare ? "Back" : "Compare", systemImage: m.compare ? "chevron.left" : "chart.bar")
                        .font(.system(size: 12, weight: .semibold)).padding(.horizontal, 12).padding(.vertical, 6)
                        .background(Capsule().fill(t.faint))
                }.buttonStyle(.plain).foregroundColor(t.text)
                Circle().fill(m.loading.contains(true) ? Color.orange : Color.green).frame(width: 6, height: 6)
                Text(m.loading.contains(true) ? "Updating…" : updatedText()).font(.system(size: 11)).foregroundColor(t.sub)
                Spacer()
                IconButton(name: "arrow.clockwise") { m.refresh() }
                IconButton(name: m.light ? "moon" : "sun.max") { m.light.toggle() }
                IconButton(name: m.pinned ? "pin.fill" : "pin") { m.pinned.toggle() }
            }
        }
        .padding(12)
        .frame(width: Size.cardW, height: Size.cardH(m), alignment: .top)
        .glass(18)
    }
    func updatedText() -> String {
        guard let u = m.updated else { return "Not updated yet" }
        let s = Int(Date().timeIntervalSince(u))
        return s < 60 ? "Updated just now" : "Updated \(s / 60)m ago"
    }
}

struct IconButton: View {
    let name: String; let action: () -> Void
    @EnvironmentObject var m: Model
    var body: some View {
        Button(action: action) { Image(systemName: name).font(.system(size: 12, weight: .medium)).frame(width: 22, height: 22) }
            .buttonStyle(.plain).foregroundColor(Theme(light: m.light).sub)
    }
}

struct Detail: View {
    let n: Int
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light)
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                AppIcon(n: n, size: 18)
                Text(appNames[n]).font(.system(size: 16, weight: .semibold)).foregroundColor(t.text)
                if let p = m.data[n]?.plan {
                    Text(p).font(.system(size: 10, weight: .semibold)).padding(.horizontal, 7).padding(.vertical, 2)
                        .background(Capsule().fill(t.faint)).foregroundColor(t.sub)
                }
                Spacer()
                Picker("", selection: $m.showUsed) { Text("Remaining").tag(false); Text("Used").tag(true) }
                    .pickerStyle(.segmented).labelsHidden().frame(width: 150)
            }
            VStack(spacing: 0) {
                if m.data[n] == nil && m.loading[n] {
                    Text("Reading \(appNames[n])…").font(.system(size: 12)).foregroundColor(t.sub).frame(maxWidth: .infinity, minHeight: 96)
                } else if m.left(n, 0) == nil && m.left(n, 1) == nil {
                    Text(m.present[n] ? "Open \(appNames[n]) and sign in, then press refresh." : signInHint(n))
                        .font(.system(size: 12)).foregroundColor(t.sub).multilineTextAlignment(.center)
                        .frame(maxWidth: .infinity, minHeight: 96).padding(.horizontal, 10)
                } else {
                    LimitRow(n: n, i: 0, label: "5 hours")
                    Divider().opacity(0.4)
                    LimitRow(n: n, i: 1, label: "Weekly")
                }
            }
            .padding(.horizontal, 12).padding(.vertical, 4)
            .background(RoundedRectangle(cornerRadius: 12).fill(t.card))
        }
    }
}

struct LimitRow: View {
    let n: Int; let i: Int; let label: String
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light)
        let v = m.shown(n, i)
        HStack {
            ZStack {
                Circle().stroke(t.faint, lineWidth: 3)
                Circle().trim(from: 0, to: CGFloat(v ?? 0) / 100).stroke(accent(n, m.light), style: StrokeStyle(lineWidth: 3, lineCap: .round)).rotationEffect(.degrees(-90))
            }.frame(width: 18, height: 18)
            Text(label).font(.system(size: 13, weight: .semibold)).foregroundColor(t.text).frame(width: 70, alignment: .leading)
            Text(m.data[n]?.rows[i].map { resetText($0.reset) } ?? "No reading").font(.system(size: 11)).foregroundColor(t.sub)
            Spacer()
            Text(v.map { "\($0)%" } ?? "—").font(.system(size: 19, weight: .medium, design: .rounded)).monospacedDigit().foregroundColor(t.text)
        }
        .frame(height: 44)
    }
}

struct CompareView: View {
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light)
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text("Compare").font(.system(size: 16, weight: .semibold)).foregroundColor(t.text)
                Spacer()
                Picker("", selection: $m.showUsed) { Text("Remaining").tag(false); Text("Used").tag(true) }
                    .pickerStyle(.segmented).labelsHidden().frame(width: 150)
            }
            ForEach(m.visible, id: \.self) { n in
                HStack(spacing: 10) {
                    AppIcon(n: n, size: 18)
                    Text(appNames[n]).font(.system(size: 13, weight: .semibold)).foregroundColor(t.text).frame(width: 86, alignment: .leading)
                    Bars(n: n, i: 0, label: "5h"); Bars(n: n, i: 1, label: "Week")
                }
                .frame(height: 48).padding(.horizontal, 10)
                .background(RoundedRectangle(cornerRadius: 12).fill(t.card))
                .onTapGesture { m.sel = n; m.compare = false }
            }
        }
    }
}

struct Bars: View {
    let n: Int; let i: Int; let label: String
    @EnvironmentObject var m: Model
    var body: some View {
        let t = Theme(light: m.light), v = m.shown(n, i)
        VStack(alignment: .leading, spacing: 3) {
            HStack { Text(label).font(.system(size: 10)).foregroundColor(t.sub); Spacer(); Text(v.map { "\($0)%" } ?? "—").font(.system(size: 11, weight: .semibold)).foregroundColor(t.text) }
            GeometryReader { g in
                ZStack(alignment: .leading) {
                    Capsule().fill(t.faint)
                    Capsule().fill(accent(n, m.light)).frame(width: g.size.width * CGFloat(v ?? 0) / 100)
                }
            }.frame(height: 5)
        }
    }
}

// MARK: - Window

final class Panel: NSPanel {
    override var canBecomeKey: Bool { true }
}

final class Widget: NSObject {
    static let shared = Widget()
    var panel: Panel!
    var closeWork: DispatchWorkItem?
    var dragStart: (mouse: NSPoint, origin: NSPoint)?
    let m = Model.shared

    func start() {
        panel = Panel(contentRect: NSRect(x: 0, y: 0, width: 300, height: 80), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        panel.isOpaque = false; panel.backgroundColor = .clear; panel.hasShadow = false
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.isMovable = false; panel.hidesOnDeactivate = false
        let host = NSHostingView(rootView: Root().environmentObject(m))
        host.wantsLayer = true; host.layer?.backgroundColor = .clear
        panel.contentView = host
        applyTheme()
        relayout()
        panel.orderFrontRegardless()
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { _ in self.relayout() }
        // Stay in front of other windows, like the Windows version.
        Timer.scheduledTimer(withTimeInterval: 2, repeats: true) { _ in if !self.m.dragging { self.panel.orderFrontRegardless() } }
    }

    func applyTheme() { panel?.appearance = NSAppearance(named: m.light ? .aqua : .darkAqua) }

    var screen: NSScreen {
        let s = NSScreen.screens
        return s.first { Int(($0.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.intValue ?? -1) == m.screenID } ?? NSScreen.main ?? s[0]
    }
    func id(_ s: NSScreen) -> Int { (s.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.intValue ?? 0 }

    func relayout() {
        guard let panel = panel, !m.dragging else { return }
        let size = Size.window(m)
        let f = screen.frame, v = screen.visibleFrame
        var o = NSPoint()
        if m.place == 0 {
            let half = (f.width - size.width) / 2
            o.x = f.midX - size.width / 2 + max(-half, min(half, m.topOffset))
            o.y = v.maxY - size.height + Size.pad - 4
        } else {
            let top = v.maxY - max(0, min(v.height - Size.stripH(m) - Size.pad * 2, m.sideY))
            o.x = m.place == 1 ? f.minX - Size.pad + 6 : f.maxX - size.width + Size.pad - 6
            o.y = top - size.height
        }
        panel.setFrame(NSRect(origin: o, size: size), display: true, animate: false)
    }

    // MARK: hover
    func hover(_ inside: Bool) {
        if inside { closeWork?.cancel(); open() }
        else { scheduleClose() }
    }
    func open() {
        closeWork?.cancel()
        if !m.expanded && !m.dragging { withAnimation(.easeOut(duration: 0.18)) { m.expanded = true } }
    }
    func scheduleClose() {
        closeWork?.cancel()
        let w = DispatchWorkItem { [self] in
            // Only close if the cursor really left the widget (resizing can fire a false "left").
            if m.pinned || panel.frame.insetBy(dx: Size.pad - 2, dy: Size.pad - 2).contains(NSEvent.mouseLocation) { return }
            withAnimation(.easeIn(duration: 0.15)) { m.expanded = false; m.compare = false }
        }
        closeWork = w
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.35, execute: w)
    }

    // MARK: drag: drop at the top for the bar, on the left/right edge for the side strip
    func dragGesture() -> some Gesture {
        DragGesture(minimumDistance: 4, coordinateSpace: .global)
            .onChanged { _ in self.dragMoved() }
            .onEnded { _ in self.dragEnded() }
    }
    func dragMoved() {
        let mouse = NSEvent.mouseLocation
        if dragStart == nil {
            m.pinned = false
            m.expanded = false
            m.dragging = true
            let size = Size.window(m)
            // Shrink to just the bar/strip, keeping it under the cursor.
            var fr = panel.frame
            if m.place == 0 { fr.origin.x = fr.midX - size.width / 2; fr.origin.y = fr.maxY - size.height }
            else if m.place == 2 { fr.origin.x = fr.maxX - size.width; fr.origin.y = fr.maxY - size.height }
            else { fr.origin.y = fr.maxY - size.height }
            fr.size = size
            panel.setFrame(fr, display: true)
            dragStart = (mouse, fr.origin)
        }
        guard let s = dragStart else { return }
        panel.setFrameOrigin(NSPoint(x: s.origin.x + mouse.x - s.mouse.x, y: s.origin.y + mouse.y - s.mouse.y))
    }
    func dragEnded() {
        guard dragStart != nil else { return }
        dragStart = nil
        let mouse = NSEvent.mouseLocation
        let scr = NSScreen.screens.first { $0.frame.contains(mouse) } ?? screen
        let f = scr.frame, v = scr.visibleFrame
        m.screenID = id(scr)
        let fr = panel.frame
        let edge: CGFloat = 70
        var place = m.place
        if mouse.x < f.minX + edge { place = 1 }
        else if mouse.x > f.maxX - edge { place = 2 }
        else if mouse.y > v.maxY - 60 || place == 0 { place = 0 }
        if place == 0 { m.topOffset = fr.midX - f.midX }
        else { m.sideY = max(0, v.maxY - (fr.maxY - Size.pad)) }
        m.dragging = false
        m.place = place
        relayout()
    }
}

// MARK: - Menu bar icon and app

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    var item: NSStatusItem!
    let m = Model.shared

    func applicationDidFinishLaunching(_ n: Notification) {
        NSApp.setActivationPolicy(.accessory)
        Widget.shared.start()
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let img = NSImage(systemSymbolName: "fuelpump", accessibilityDescription: "Tankful") { img.isTemplate = true; item.button?.image = img }
        let menu = NSMenu(); menu.delegate = self; item.menu = menu
        m.refresh()
        // Codex and Antigravity every minute; Claude every two (it opens Claude Code to read).
        var tick = 0
        Timer.scheduledTimer(withTimeInterval: 60, repeats: true) { _ in
            tick += 1
            self.m.refresh(1); self.m.refresh(2)
            if tick % 2 == 0 { self.m.refresh(0) }
        }
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        func add(_ title: String, _ on: Bool = false, _ action: @escaping () -> Void) {
            let i = NSMenuItem(title: title, action: #selector(run(_:)), keyEquivalent: "")
            i.target = self; i.state = on ? .on : .off; i.representedObject = action as AnyObject
            menu.addItem(i)
        }
        menu.addItem(withTitle: "Tankful", action: nil, keyEquivalent: "").isEnabled = false
        menu.addItem(.separator())
        menu.addItem(withTitle: "Position", action: nil, keyEquivalent: "").isEnabled = false
        add("  Top of the screen", m.place == 0) { self.m.place = 0 }
        add("  Left side", m.place == 1) { self.m.place = 1 }
        add("  Right side", m.place == 2) { self.m.place = 2 }
        add("  Side: icons only", m.icons) { self.m.icons.toggle() }
        menu.addItem(.separator())
        menu.addItem(withTitle: "Show apps", action: nil, keyEquivalent: "").isEnabled = false
        for n in 0..<3 {
            add("  " + appNames[n] + (m.present[n] ? "" : " (not found)"), !m.hidden[n]) {
                var h = self.m.hidden; h[n].toggle()
                if h.allSatisfy({ $0 }) { return }   // always keep at least one
                self.m.hidden = h
            }
        }
        menu.addItem(.separator())
        add("Show used instead of remaining", m.showUsed) { self.m.showUsed.toggle() }
        add("Light theme", m.light) { self.m.light.toggle() }
        if #available(macOS 13.0, *) {
            add("Open at login", SMAppService.mainApp.status == .enabled) {
                if SMAppService.mainApp.status == .enabled { try? SMAppService.mainApp.unregister() } else { try? SMAppService.mainApp.register() }
            }
        }
        add("Refresh now") { self.m.refresh() }
        menu.addItem(.separator())
        add("About Tankful \(Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "")") {
            NSWorkspace.shared.open(URL(string: "https://tankful.tech")!)
        }
        let q = NSMenuItem(title: "Quit Tankful", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        menu.addItem(q)
    }
    @objc func run(_ sender: NSMenuItem) { (sender.representedObject as? () -> Void)?() }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.run()
