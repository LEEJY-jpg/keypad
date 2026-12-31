import Foundation
import IOKit
import IOUSBHost
import KeypadCore

// 키패드(1189:8890)에 데이터를 보낸다. 규칙은 docs/protocol.md 참고.
struct PadError: LocalizedError { let m: String; init(_ m: String) { self.m = m }; var errorDescription: String? { m } }

// 연결된 키패드마다 쓰기용 인터페이스를 하나씩 넘긴다.
private func eachInterface(_ body: (io_service_t, USBPad) throws -> Void) throws {
  let match: [String: Any] = ["IOProviderClass": "IOUSBHostInterface", "idVendor": 0x1189, "idProduct": 0x8890, "bInterfaceNumber": 1, "bConfigurationValue": 1]
  var it: io_iterator_t = 0
  guard IOServiceGetMatchingServices(kIOMainPortDefault, match as CFDictionary, &it) == KERN_SUCCESS else { throw PadError("USB 장치를 찾지 못했습니다.") }
  defer { IOObjectRelease(it) }
  while case let s = IOIteratorNext(it), s != 0 {
    defer { IOObjectRelease(s) }
    var entry: UInt64 = 0
    let up = IOOptionBits(kIORegistryIterateRecursively | kIORegistryIterateParents)
    guard IORegistryEntryGetRegistryEntryID(s, &entry) == KERN_SUCCESS,
          let port = IORegistryEntrySearchCFProperty(s, kIOServicePlane, "locationID" as CFString, kCFAllocatorDefault, up) as? NSNumber else { continue }
    try body(s, USBPad(entry: entry, port: port.uint32Value))
  }
}

func usbPads() -> [USBPad] {
  var a: [USBPad] = []
  try? eachInterface { a.append($1) }
  return a
}

func usbSend(_ ps: [[UInt8]], to port: UInt32) throws {
  var found = false
  try eachInterface { s, p in
    guard p.port == port, !found else { return }
    found = true; try write(ps, s)
  }
  if !found { throw PadError("키패드가 연결되어 있지 않습니다. USB 케이블을 확인해 주세요.") }
}

private func write(_ ps: [[UInt8]], _ s: io_service_t) throws {
  let i = try IOUSBHostInterface(__ioService: s, options: [], queue: nil, interestHandler: nil)
  defer { i.destroy() }
  let d = i.interfaceDescriptor.pointee
  guard d.bInterfaceClass == 3, d.bInterfaceSubClass == 0, d.bInterfaceProtocol == 0 else { throw PadError("예상한 키패드가 아닙니다.") }
  let pipe = try i.copyPipe(withAddress: 0x02)
  let done = DispatchSemaphore(value: 0); var failure: Error?
  DispatchQueue.global().async {
    do {
      for p in ps {
        var n = 0
        try pipe.__sendIORequest(with: NSMutableData(data: Data(p)), bytesTransferred: &n, completionTimeout: 0)
        if n != 64 { throw PadError("데이터가 일부만 전송됐습니다.") }
      }
    } catch { failure = error }
    done.signal()
  }
  if done.wait(timeout: .now() + 3) == .timedOut { try? pipe.__abort(with: .synchronous); _ = done.wait(timeout: .now() + 1); throw PadError("키패드가 응답하지 않습니다. 케이블을 뺐다가 다시 꽂아 주세요.") }
  if let e = failure { throw e }
}

// 자체 시험에서 가짜로 바꿔 끼운다.
var sendToPad: ([[UInt8]], UInt32) throws -> Void = { try usbSend($0, to: $1) }
var connectedPads: () -> [USBPad] = usbPads
