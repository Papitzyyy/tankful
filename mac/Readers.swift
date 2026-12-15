// Usage readers for macOS. Same approach as the Windows Readers.cs:
// each reader asks the AI app that is installed and signed in, so the numbers
// always belong to whichever account is signed in there right now.
// Only numbers are read. Tankful never opens sign-in or credential files.
import Foundation

struct Row { var left: Int; var reset: Double; var at: Double }   // percent left, reset (unix s, 0 = none)
struct Reading { var rows: [Row?] = [nil, nil]; var plan: String? = nil }

enum Readers {
    static let home = FileManager.default.homeDirectoryForCurrentUser.path
    static func now() -> Double { Date().timeIntervalSince1970 }

    static func reading(_ left: Double, _ reset: Double, _ at: Double) -> Row? {
        let n = now()
        if left.isNaN || left < 0 || left > 100 || at > n + 30 || at < n - 900 { return nil }
        if reset != 0 && reset <= n { return nil }
        return Row(left: Int(left.rounded()), reset: reset, at: at)
    }
    static func num(_ o: Any?) -> Double? {
        if let n = o as? NSNumber, CFGetTypeID(n) != CFBooleanGetTypeID() { let d = n.doubleValue; return d.isFinite ? d : nil }
        return nil
    }
    static func get(_ o: Any?, _ keys: String...) -> Any? {
        var cur = o
        for k in keys { guard let d = cur as? [String: Any] else { return nil }; cur = d[k] }
        return cur
    }
    static func used(_ v: Any?, _ resetSec: Any?, _ at: Double) -> Row? {
        guard let v = num(v), let r = num(resetSec), r > 0 else { return nil }
        return reading(100 - v, r, at)
    }
    static func parse(_ s: String) -> Any? {
        guard let d = s.data(using: .utf8) else { return nil }
        return try? JSONSerialization.jsonObject(with: d)
    }
    static func planName(_ t: String?) -> String? {
        guard let t = t, !t.isEmpty, t != "unknown" else { return nil }
        return t.lowercased().capitalized
    }

    // ---------- Where each app lives ----------
    // Apps opened from Finder get a short PATH, so ask the login shell once for the real one.
    static let shellPath: String = {
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/zsh")
        p.arguments = ["-lc", "printf %s \"$PATH\""]
        let out = Pipe(); p.standardOutput = out; p.standardError = FileHandle.nullDevice
        p.standardInput = FileHandle.nullDevice
        do { try p.run() } catch { return "" }
        let deadline = Date().addingTimeInterval(5)
        while p.isRunning && Date() < deadline { usleep(50_000) }
        if p.isRunning { p.terminate(); return "" }
        return String(data: out.fileHandleForReading.readDataToEndOfFile(), encoding: .utf8) ?? ""
    }()
    static var fullPath: String {
        let base = ["\(home)/.local/bin", "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin", "/bin", "/usr/sbin", "/sbin"]
        var parts = shellPath.split(separator: ":").map(String.init)
        for b in base where !parts.contains(b) { parts.append(b) }
        return parts.joined(separator: ":")
    }
    static func find(_ name: String, _ extra: [String]) -> String? {
        let fm = FileManager.default
        for p in extra where fm.isExecutableFile(atPath: p) { return p }
        for d in fullPath.split(separator: ":") {
            let p = "\(d)/\(name)"
            if fm.isExecutableFile(atPath: p) { return p }
        }
        return nil
    }
    static func claudeExe() -> String? {
        find("claude", ["\(home)/.local/bin/claude", "\(home)/.claude/local/claude", "/opt/homebrew/bin/claude", "/usr/local/bin/claude"])
    }
    static func codexExe() -> String? {
        find("codex", ["/opt/homebrew/bin/codex", "/usr/local/bin/codex", "/Applications/Codex.app/Contents/Resources/codex"])
    }
    static func agyExe() -> String? {
        find("agy", ["\(home)/.local/bin/agy", "/opt/homebrew/bin/agy", "/usr/local/bin/agy",
                     "/Applications/Antigravity.app/Contents/Resources/app/bin/agy"])
    }
    static var codexHome: String { ProcessInfo.processInfo.environment["CODEX_HOME"] ?? "\(home)/.codex" }

    static func installed(_ n: Int) -> Bool {
        switch n {
        case 0: return claudeExe() != nil
        case 1: return codexExe() != nil || FileManager.default.fileExists(atPath: "\(codexHome)/sessions")
        default: return agyExe() != nil
        }
    }

    static func read(_ n: Int) -> Reading {
        switch n {
        case 0: return claude()
        case 2: return agy()
        default:
            var r = codex()
            if r.rows[0] == nil || r.rows[1] == nil {
                let f = sessions()
                r.rows[0] = r.rows[0] ?? f[0]; r.rows[1] = r.rows[1] ?? f[1]
            }
            return r
        }
    }

    static func env(_ extra: [String: String] = [:]) -> [String: String] {
        var e = ProcessInfo.processInfo.environment
        e["PATH"] = fullPath
        for (k, v) in extra { e[k] = v }
        return e
    }

    // ---------- Codex: ask the Codex app server ----------
    static func codex() -> Reading {
        var res = Reading()
        guard let exe = codexExe() else { return res }
        let p = Process()
        p.executableURL = URL(fileURLWithPath: exe)
        p.arguments = ["app-server"]
        p.currentDirectoryURL = URL(fileURLWithPath: home)
        p.environment = env()
        let inp = Pipe(), out = Pipe()
        p.standardInput = inp; p.standardOutput = out; p.standardError = FileHandle.nullDevice
        do { try p.run() } catch { return res }
        func send(_ s: String) { if let d = (s + "\n").data(using: .utf8) { try? inp.fileHandleForWriting.write(contentsOf: d) } }
        let lock = NSLock()
        var buffer = Data(), limits = false, account = false
        out.fileHandleForReading.readabilityHandler = { h in
            let chunk = h.availableData
            if chunk.isEmpty { h.readabilityHandler = nil; return }
            lock.lock(); defer { lock.unlock() }
            buffer.append(chunk)
            while let nl = buffer.firstIndex(of: 0x0A) {
                let line = String(data: buffer[buffer.startIndex..<nl], encoding: .utf8) ?? ""
                buffer.removeSubrange(buffer.startIndex...nl)
                let r = parse(line)
                guard let id = num(get(r, "id")) else { continue }
                switch Int(id) {
                case 1 where get(r, "error") == nil:
                    send("{\"method\":\"initialized\"}")
                    send("{\"method\":\"account/rateLimits/read\",\"id\":2,\"params\":{}}")
                    send("{\"method\":\"account/read\",\"id\":3,\"params\":{}}")
                case 2: codexRows(get(r, "result"), &res); limits = true
                case 3: res.plan = planName(get(r, "result", "account", "planType") as? String) ?? res.plan; account = true
                default: break
                }
            }
        }
        send("{\"method\":\"initialize\",\"id\":1,\"params\":{\"clientInfo\":{\"name\":\"tankful\",\"version\":\"2.9.8\"}}}")
        let end = Date().addingTimeInterval(14)
        var lastLimits: Date? = nil
        while Date() < end && p.isRunning {
            lock.lock(); let l = limits, a = account; lock.unlock()
            if l && a { break }
            if l { if lastLimits == nil { lastLimits = Date() } else if Date().timeIntervalSince(lastLimits!) > 1.5 { break } }
            usleep(40_000)
        }
        out.fileHandleForReading.readabilityHandler = nil
        try? inp.fileHandleForWriting.close()
        if p.isRunning { p.terminate() }
        lock.lock(); defer { lock.unlock() }
        return res
    }
    static func codexRows(_ r: Any?, _ res: inout Reading) {
        guard let q = get(r, "rateLimitsByLimitId", "codex") ?? get(r, "rateLimits") else { return }
        if let id = get(q, "limitId") as? String, !id.isEmpty, id != "codex" { return }
        if res.plan == nil { res.plan = planName(get(q, "planType") as? String) }
        let n = now()
        for w in [get(q, "primary"), get(q, "secondary")] {
            guard let mins = num(get(w, "windowDurationMins")) else { continue }
            let i = mins == 300 ? 0 : mins == 10080 ? 1 : -1
            if i < 0 { continue }
            res.rows[i] = used(get(w, "usedPercent"), get(w, "resetsAt"), n)
        }
    }

    // ---------- Codex backup: its local usage history ----------
    // After an account switch the history still holds the old account's numbers,
    // so anything written before the latest sign-in is ignored.
    static func sessions() -> [Row?] {
        var rows: [Row?] = [nil, nil]
        let fm = FileManager.default
        let root = "\(codexHome)/sessions"
        var signedIn = 0.0
        if let a = try? fm.attributesOfItem(atPath: "\(codexHome)/auth.json"), let d = a[.modificationDate] as? Date { signedIn = d.timeIntervalSince1970 }
        var files: [String] = []
        let cal = Calendar.current
        for day in 0..<8 {
            guard let d = cal.date(byAdding: .day, value: -day, to: Date()) else { continue }
            let c = cal.dateComponents([.year, .month, .day], from: d)
            let dir = String(format: "%@/%04d/%02d/%02d", root, c.year!, c.month!, c.day!)
            if let list = try? fm.contentsOfDirectory(atPath: dir) {
                files += list.filter { $0.hasSuffix(".jsonl") }.sorted(by: >).prefix(16).map { "\(dir)/\($0)" }
            }
        }
        let iso = ISO8601DateFormatter(); iso.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        let iso2 = ISO8601DateFormatter()
        var budget = 16 * 1024 * 1024
        for file in files {
            if budget <= 0 { break }
            guard let h = FileHandle(forReadingAtPath: file) else { continue }
            defer { try? h.close() }
            let size = (try? h.seekToEnd()) ?? 0
            let len = Int(min(min(size, 524_288), UInt64(budget))); budget -= len
            try? h.seek(toOffset: size - UInt64(len))
            guard let data = try? h.read(upToCount: len), let text = String(data: data, encoding: .utf8) else { continue }
            for l in text.split(separator: "\n").reversed() {
                guard l.contains("\"rate_limits\""), l.contains("\"token_count\"") else { continue }
                let e = parse(String(l))
                guard get(e, "payload", "type") as? String == "token_count", let q = get(e, "payload", "rate_limits") else { continue }
                if let lid = get(q, "limit_id") as? String, !lid.isEmpty, lid != "codex" { continue }
                guard let ts = get(e, "timestamp") as? String, let date = iso.date(from: ts) ?? iso2.date(from: ts) else { continue }
                let at = date.timeIntervalSince1970
                if at < signedIn { continue }
                for w in [get(q, "primary"), get(q, "secondary")] {
                    guard let mins = num(get(w, "window_minutes")) else { continue }
                    let i = mins == 300 ? 0 : mins == 10080 ? 1 : -1
                    if i < 0 { continue }
                    if let v = used(get(w, "used_percent"), get(w, "resets_at"), at), v.at > (rows[i]?.at ?? 0) { rows[i] = v }
                }
            }
        }
        return rows
    }

    // ---------- Antigravity: agy usage --json ----------
    static func agy() -> Reading {
        var res = Reading()
        guard let exe = agyExe() else { return res }
        let p = Process()
        p.executableURL = URL(fileURLWithPath: exe)
        p.arguments = ["usage", "--json"]
        p.currentDirectoryURL = URL(fileURLWithPath: home)
        p.environment = env(["AGY_CLI_DISABLE_AUTO_UPDATE": "true"])
        let out = Pipe()
        p.standardOutput = out; p.standardError = FileHandle.nullDevice; p.standardInput = FileHandle.nullDevice
        do { try p.run() } catch { return res }
        var data = Data(); let lock = NSLock()
        out.fileHandleForReading.readabilityHandler = { h in
            let c = h.availableData
            if c.isEmpty { h.readabilityHandler = nil; return }
            lock.lock(); data.append(c); lock.unlock()
        }
        let end = Date().addingTimeInterval(15)
        while p.isRunning && Date() < end { usleep(50_000) }
        if p.isRunning { p.terminate(); return res }
        usleep(100_000)
        out.fileHandleForReading.readabilityHandler = nil
        lock.lock(); data.append(out.fileHandleForReading.readDataToEndOfFile()); let text = String(data: data, encoding: .utf8) ?? ""; lock.unlock()
        let report = parse(text)
        guard get(report, "status") as? String == "SUCCESS", let groups = get(report, "command", "data", "groups") as? [Any] else { return res }
        let iso = ISO8601DateFormatter(); iso.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        let iso2 = ISO8601DateFormatter()
        let n = now()
        for g in groups {
            guard let buckets = get(g, "buckets") as? [Any] else { continue }
            for b in buckets {
                let win = get(b, "window") as? String
                let i = win == "5h" ? 0 : win == "weekly" ? 1 : -1
                guard i >= 0, let f = num(get(b, "remaining_fraction")) else { continue }
                var reset = 0.0
                if let s = get(b, "reset_time") as? String, let d = iso.date(from: s) ?? iso2.date(from: s) { reset = d.timeIntervalSince1970 }
                guard let v = reading(f * 100, reset, n) else { continue }
                if let o = res.rows[i] {
                    if v.left < o.left || (v.left == o.left && o.reset == 0 && v.reset != 0) { res.rows[i] = v }
                } else { res.rows[i] = v }
            }
        }
        return res
    }

    // ---------- Claude: Claude Code's own /usage screen, in a hidden terminal ----------
    // An empty folder that only Tankful uses, so Claude Code never opens a real project.
    static func ownFolder() -> String {
        let d = "\(home)/Library/Application Support/Tankful/claude"
        try? FileManager.default.createDirectory(atPath: d, withIntermediateDirectories: true)
        return d
    }
    static func claude() -> Reading {
        var res = Reading()
        guard let exe = claudeExe() else { return res }
        let cwd = ownFolder()
        // `script` gives Claude Code a real terminal (pty) without any extra library.
        let inner = "stty cols 126 rows 48 2>/dev/null; exec \(shq(exe)) --strict-mcp-config --setting-sources user --settings '{\"disableAllHooks\":true}' --tools '' -- /usage"
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/script")
        p.arguments = ["-q", "/dev/null", "/bin/sh", "-c", inner]
        p.currentDirectoryURL = URL(fileURLWithPath: cwd)
        p.environment = env(["TERM": "xterm-256color", "DISABLE_AUTOUPDATER": "1", "COLUMNS": "126", "LINES": "48"])
        let inp = Pipe(), out = Pipe()
        p.standardInput = inp; p.standardOutput = out; p.standardError = out
        do { try p.run() } catch { return res }
        func write(_ s: String) { if let d = s.data(using: .utf8) { try? inp.fileHandleForWriting.write(contentsOf: d) } }
        let lock = NSLock()
        var text = "", found: [Row?]? = nil, answered = false
        out.fileHandleForReading.readabilityHandler = { h in
            let c = h.availableData
            if c.isEmpty { h.readabilityHandler = nil; return }
            let chunk = String(decoding: c, as: UTF8.self)
            lock.lock(); defer { lock.unlock() }
            if chunk.contains("\u{1b}[6n") { write("\u{1b}[1;1R") }
            text += chunk
            if text.count > 90_000 { text = String(text.suffix(90_000)) }
            let flat = strip(text)
            // First run only: Claude Code asks whether to trust Tankful's own empty folder. Say yes.
            if !answered && flat.contains("Itrustthisfolder") {
                answered = true
                DispatchQueue.global().asyncAfter(deadline: .now() + 0.4) { write("\u{1b}[B")
                    DispatchQueue.global().asyncAfter(deadline: .now() + 0.3) { write("\r") } }
            }
            if let rows = claudeRows(flat), rows[0] != nil, rows[1] != nil { found = rows }
        }
        let end = Date().addingTimeInterval(18)
        while Date() < end && p.isRunning {
            lock.lock(); let f = found; lock.unlock()
            if f != nil { break }
            usleep(60_000)
        }
        out.fileHandleForReading.readabilityHandler = nil
        if p.isRunning { p.terminate() }
        lock.lock(); defer { lock.unlock() }
        if let f = found { res.rows = f }
        if ProcessInfo.processInfo.environment["TANKFUL_DEBUG"] != nil {
            try? strip(text).write(toFile: NSTemporaryDirectory() + "tankful-claude.txt", atomically: true, encoding: .utf8)
        }
        return res
    }
    static func shq(_ s: String) -> String { "'" + s.replacingOccurrences(of: "'", with: "'\\''") + "'" }

    static let vt = try! NSRegularExpression(pattern: "\\u001B\\[[0-?]*[ -/]*[@-~]|\\u001B\\][^\\u0007\\u001B]*(\\u0007|\\u001B\\\\)|\\u001B[@-Z\\\\-_]")
    static let ws = try! NSRegularExpression(pattern: "[\\s\\u0000-\\u001f]")
    static func strip(_ s: String) -> String {
        let r = NSRange(s.startIndex..., in: s)
        let a = vt.stringByReplacingMatches(in: s, range: r, withTemplate: "")
        return ws.stringByReplacingMatches(in: a, range: NSRange(a.startIndex..., in: a), withTemplate: "")
    }
    static let pair = try! NSRegularExpression(pattern: "(\\d{1,3})%used\\W{0,3}resets([a-z\\d,:]+)\\([^)]*\\)Currentweek\\(allmodels\\)[^\\d%]{0,140}(\\d{1,3})%used\\W{0,3}resets([a-z\\d,:]+)\\(", options: [.caseInsensitive])
    static func claudeRows(_ t: String) -> [Row?]? {
        guard let m = pair.firstMatch(in: t, range: NSRange(t.startIndex..., in: t)) else { return nil }
        func g(_ i: Int) -> String { String(t[Range(m.range(at: i), in: t)!]) }
        let n = now()
        return [reading(Double(100 - Int(g(1))!), resetTime(g(2), false), n),
                reading(Double(100 - Int(g(3))!), resetTime(g(4), true), n)]
    }
    static let whenRe = try! NSRegularExpression(pattern: "^(?:([A-Za-z]{3})(\\d{1,2}),?)?(\\d{1,2})(?::(\\d\\d))?(am|pm)", options: [.caseInsensitive])
    static func resetTime(_ s: String, _ weekly: Bool) -> Double {
        guard let m = whenRe.firstMatch(in: s, range: NSRange(s.startIndex..., in: s)) else { return 0 }
        func g(_ i: Int) -> String? { let r = m.range(at: i); return r.location == NSNotFound ? nil : String(s[Range(r, in: s)!]) }
        let dated = g(1) != nil
        if weekly && !dated { return 0 }
        let cal = Calendar.current
        let nowD = Date()
        var c = cal.dateComponents([.year, .month, .day], from: nowD)
        if dated {
            let months = "janfebmaraprmayjunjulaugsepoctnovdec"
            guard let r = months.range(of: g(1)!.lowercased()) else { return 0 }
            let idx = months.distance(from: months.startIndex, to: r.lowerBound)
            if idx % 3 != 0 { return 0 }
            c.month = idx / 3 + 1; c.day = Int(g(2)!)
        }
        c.hour = (Int(g(3)!)! % 12) + (g(5)!.lowercased() == "pm" ? 12 : 0)
        c.minute = Int(g(4) ?? "0") ?? 0
        guard var r = cal.date(from: c) else { return 0 }
        if r <= nowD { r = cal.date(byAdding: dated ? .year : .day, value: 1, to: r) ?? r }
        if r.timeIntervalSince(nowD) / 3600 > (weekly ? 169 : 5.1) { return 0 }
        return r.timeIntervalSince1970
    }
}
