// swift-tools-version:5.9
import PackageDescription

let package = Package(
  name: "KeypadOverlay",
  platforms: [.macOS(.v13)],
  targets: [
    .target(name: "KeypadCore"),
    .executableTarget(name: "KeypadOverlay", dependencies: ["KeypadCore"]),
    .testTarget(name: "KeypadCoreTests", dependencies: ["KeypadCore"]),
  ]
)
