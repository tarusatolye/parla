import CoreGraphics
import Foundation

enum Gamma {
    /// Kelvin → linear RGB multipliers (Tanner Helland approximation), normalised so 6500 K ≈ (1,1,1).
    static func kelvinToRGB(_ kelvin: Double) -> (r: Double, g: Double, b: Double) {
        func raw(_ k: Double) -> (Double, Double, Double) {
            let t = k / 100
            var r, g, b: Double
            if t <= 66 { r = 255 } else { r = 329.698727446 * pow(t - 60, -0.1332047592) }
            if t <= 66 { g = 99.4708025861 * log(t) - 161.1195681661 } else { g = 288.1221695283 * pow(t - 60, -0.0755148492) }
            if t >= 66 { b = 255 } else if t <= 19 { b = 0 } else { b = 138.5177312231 * log(t - 10) - 305.0447927307 }
            func c(_ x: Double) -> Double { min(255, max(0, x)) / 255 }
            r = c(r); g = c(g); b = c(b)
            return (r, g, b)
        }
        let base = raw(6500), cur = raw(kelvin)
        return (min(1, cur.0 / base.0), min(1, cur.1 / base.1), min(1, cur.2 / base.2))
    }

    static func apply(display: CGDirectDisplayID, r: Double, g: Double, b: Double) {
        if abs(r - 1) < 0.001, abs(g - 1) < 0.001, abs(b - 1) < 0.001 {
            // Neutral: hand control back to ColorSync only if nothing else is tinted.
            writeTable(display, r, g, b)
            return
        }
        writeTable(display, r, g, b)
    }

    private static func writeTable(_ display: CGDirectDisplayID, _ r: Double, _ g: Double, _ b: Double) {
        let n = 256
        var rt = [CGGammaValue](repeating: 0, count: n)
        var gt = rt, bt = rt
        for i in 0..<n {
            let x = Double(i) / Double(n - 1)
            rt[i] = CGGammaValue(x * r); gt[i] = CGGammaValue(x * g); bt[i] = CGGammaValue(x * b)
        }
        CGSetDisplayTransferByTable(display, UInt32(n), rt, gt, bt)
    }
}
