// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Parla",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(
            name: "Parla",
            path: "Sources/Parla",
            linkerSettings: [
                .linkedFramework("IOKit"),
                .linkedFramework("CoreGraphics"),
                .linkedFramework("AppKit"),
                .linkedFramework("SwiftUI"),
            ]
        )
    ]
)
