import Foundation
import IOKit

// Private IOKit symbols used for DDC/CI on Apple Silicon (same as MonitorControl / m1ddc).
typealias IOAVServiceRef = CFTypeRef

@_silgen_name("IOAVServiceCreateWithService")
func IOAVServiceCreateWithService(_ allocator: CFAllocator?, _ service: io_service_t) -> Unmanaged<CFTypeRef>?
@_silgen_name("IOAVServiceReadI2C")
func IOAVServiceReadI2C(_ service: CFTypeRef, _ chipAddress: UInt32, _ offset: UInt32, _ outputBuffer: UnsafeMutableRawPointer, _ outputBufferSize: UInt32) -> IOReturn
@_silgen_name("IOAVServiceWriteI2C")
func IOAVServiceWriteI2C(_ service: CFTypeRef, _ chipAddress: UInt32, _ offset: UInt32, _ inputBuffer: UnsafeRawPointer, _ inputBufferSize: UInt32) -> IOReturn

enum VCP {
    static let brightness: UInt8 = 0x10
    static let contrast: UInt8 = 0x12
    static let inputSource: UInt8 = 0x60
}

struct InputSourceInfo { let code: Int; let name: String }
let knownInputs: [InputSourceInfo] = [
    .init(code: 0x01, name: "VGA 1"), .init(code: 0x03, name: "DVI 1"),
    .init(code: 0x0F, name: "DisplayPort 1"), .init(code: 0x10, name: "DisplayPort 2"),
    .init(code: 0x11, name: "HDMI 1"), .init(code: 0x12, name: "HDMI 2"),
    .init(code: 0x1B, name: "USB-C"),
]

/// A DDC/CI channel to one external monitor.
final class DDCChannel {
    let service: CFTypeRef
    let lock = NSLock()
    init(service: CFTypeRef) { self.service = service }

    private func checksum(_ bytes: [UInt8]) -> UInt8 {
        bytes.reduce(UInt8(0x6E) ^ UInt8(0x51)) { $0 ^ $1 }
    }

    @discardableResult
    func set(_ vcp: UInt8, _ value: Int) -> Bool {
        lock.lock(); defer { lock.unlock() }
        var packet: [UInt8] = [0x84, 0x03, vcp, UInt8((value >> 8) & 0xFF), UInt8(value & 0xFF)]
        packet.append(checksum(packet))
        for attempt in 0..<3 {
            _ = attempt
            let r = IOAVServiceWriteI2C(service, 0x37, 0x51, &packet, UInt32(packet.count))
            usleep(10_000)
            if r == kIOReturnSuccess { return true }
            usleep(20_000)
        }
        return false
    }

    func get(_ vcp: UInt8) -> (current: Int, max: Int)? {
        lock.lock(); defer { lock.unlock() }
        var request: [UInt8] = [0x82, 0x01, vcp]
        request.append(checksum(request))
        for _ in 0..<3 {
            var reply = [UInt8](repeating: 0, count: 12)
            let w = IOAVServiceWriteI2C(service, 0x37, 0x51, &request, UInt32(request.count))
            usleep(50_000)
            let r = IOAVServiceReadI2C(service, 0x37, 0x51, &reply, UInt32(reply.count))
            if w == kIOReturnSuccess, r == kIOReturnSuccess, reply[2] == 0x02, reply[3] == 0x00 {
                let maxV = Int(reply[6]) << 8 | Int(reply[7])
                let cur = Int(reply[8]) << 8 | Int(reply[9])
                return (cur, maxV)
            }
            usleep(30_000)
        }
        return nil
    }
}

enum DDCScanner {
    /// Returns DDC channels for every external display connector, in registry order.
    static func externalChannels() -> [DDCChannel] {
        var result: [DDCChannel] = []
        guard let matching = IOServiceMatching("DCPAVServiceProxy") else { return [] }
        var iter: io_iterator_t = 0
        guard IOServiceGetMatchingServices(kIOMainPortDefault, matching, &iter) == KERN_SUCCESS else { return [] }
        defer { IOObjectRelease(iter) }
        var entry = IOIteratorNext(iter)
        while entry != 0 {
            defer { IOObjectRelease(entry); entry = IOIteratorNext(iter) }
            let loc = IORegistryEntryCreateCFProperty(entry, "Location" as CFString, kCFAllocatorDefault, 0)?.takeRetainedValue() as? String
            guard loc == "External" else { continue }
            if let svc = IOAVServiceCreateWithService(kCFAllocatorDefault, entry)?.takeRetainedValue() {
                result.append(DDCChannel(service: svc))
            }
        }
        return result
    }
}
