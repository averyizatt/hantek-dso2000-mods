"""Save a Hantek DSO2x1x screenshot to the PC over the rear USB cable.
Only sends queries (*IDN? and DISPlay:DATA?); changes no settings."""
import io, struct, sys, time
from datetime import datetime
from pathlib import Path

class Scope:
    def __init__(self, out, inn):
        self.out, self.inn, self.tag = out, inn, 0
    def _msg(self, kind, n, attr=0, body=b""):
        self.tag = self.tag % 255 + 1
        p = struct.pack("<BBBxLBxxx", kind, self.tag, 255 - self.tag, n, attr) + body
        self.out.write(p + b"\0" * (-len(p) % 4), 3000)
    def ask(self, q, timeout=5000, chunk=1 << 20, limit=8 << 20):
        assert q.endswith("?"), "queries only"
        b = q.encode() + b"\n"
        self._msg(1, len(b), 1, b)
        data = b""
        while len(data) < limit:
            self._msg(2, chunk)
            r = bytes(self.inn.read(chunk + 512, timeout))
            if len(r) < 12 or r[0] != 2: raise RuntimeError(f"unexpected reply header {r[:12].hex()}")
            n, eom = struct.unpack("<L", r[4:8])[0], r[8] & 1
            body = r[12:]
            while len(body) < n:
                more = bytes(self.inn.read(chunk + 512, timeout))
                if not more: break
                body += more
            data += body[:n]
            if eom or n == 0: break
        return data

def find_bmp(raw):
    """Return the BMP inside a reply, with or without an IEEE '#9...' length prefix."""
    i = raw.find(b"BM", 0, 64)
    if i < 0: return None
    size = struct.unpack_from("<L", raw, i + 2)[0]
    return raw[i:i + size] if 54 < size <= len(raw) - i else raw[i:]

def connect():
    import usb.core, usb.util, libusb_package
    dev = usb.core.find(idVendor=0x049F, idProduct=0x505E, backend=libusb_package.get_libusb1_backend())
    if dev is None: raise SystemExit("Scope not found. Is it on, with the back USB cable plugged into this PC?")
    intf = next(i for i in dev.get_active_configuration() if i.bInterfaceClass == 0xFE and i.bInterfaceSubClass == 3)
    usb.util.claim_interface(dev, intf)
    ep = lambda d: next(e for e in intf if usb.util.endpoint_type(e.bmAttributes) == 2 and usb.util.endpoint_direction(e.bEndpointAddress) == d)
    return Scope(ep(usb.util.ENDPOINT_OUT), ep(usb.util.ENDPOINT_IN))

def main():
    s = connect()
    print("Connected:", s.ask("*IDN?").decode("latin1").strip())
    t = time.time(); raw = s.ask("DISPlay:DATA?", 15000)
    print(f"Received {len(raw)} bytes in {time.time()-t:.1f} s")
    d = Path(__file__).parent / "screenshots"; d.mkdir(exist_ok=True)
    f = d / datetime.now().strftime("scope_%Y%m%d_%H%M%S")
    bmp = find_bmp(raw)
    if bmp:
        from PIL import Image
        try:
            im = Image.open(io.BytesIO(bmp)); im.convert("RGB").save(f.with_suffix(".png"))
            print("Saved", f.with_suffix(".png"), im.size); return
        except Exception as e: print("Could not decode the picture:", e)
    f.with_suffix(".raw").write_bytes(raw); print("Saved raw reply", f.with_suffix(".raw"), "starts", raw[:32])

if __name__ == "__main__": main()
