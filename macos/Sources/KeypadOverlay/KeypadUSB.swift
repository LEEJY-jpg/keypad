import Foundation
import IOKit
import IOUSBHost

// 키패드(1189:8890)에 데이터를 보낸다. 규칙은 docs/protocol.md 참고.
struct PadError: LocalizedError { let m: String; init(_ m: String) { self.m = m }; var errorDescription: String? { m } }

func usbSend(_ ps: [[UInt8]]) throws {
  let match: [String: Any] = ["IOProviderClass": "IOUSBHostInterface", "idVendor": 0x1189, "idProduct": 0x8890, "bInterfaceNumber": 1, "bConfigurationValue": 1]
  var it: io_iterator_t = 0
  guard IOServiceGetMatchingServices(kIOMainPortDefault, match as CFDictionary, &it) == KERN_SUCCESS else { throw PadError("USB 장치를 찾지 못했습니다.") }
  defer { IOObjectRelease(it) }
  let s = IOIteratorNext(it); guard s != 0 else { throw PadError("키패드가 연결되어 있지 않습니다. USB 케이블을 확인해 주세요.") }
  defer { IOObjectRelease(s) }
  let s2 = IOIteratorNext(it); if s2 != 0 { IOObjectRelease(s2); throw PadError("같은 키패드가 두 개 이상 연결되어 있습니다. 하나만 연결해 주세요.") }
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

// 자체 시험에서 가짜 전송으로 바꿔 끼운다.
var sendToPad: ([[UInt8]]) throws -> Void = usbSend
