"""Shows or changes the model that a Hantek DSO2000 reports, over the rear USB cable.

python set_model.py show       only reads, changes nothing
python set_model.py DSO2C15    changes the model name only
python set_model.py DSO2D15    changes the model name and switches the generator on
python set_model.py restore    puts the first values back

Works on an unmodified scope. Windows needs the WinUSB driver for it. Needs: python -m pip install pyusb libusb-package
The first values are kept in original_values.json next to this file before anything is sent. Keep that file."""
import hashlib, json, re, struct, sys, time
from pathlib import Path

KEEP = Path(__file__).with_name('original_values.json')
MODEL, PCB, SERIAL = 'PRIVate:SET:MODEl', 'PRIVate:SET:PCB', 'PRIVate:SET:SERIal'
UNPLUG = "When you are done, unplug the USB cable. Until then the scope's own buttons may be locked."

class Scope:
    def __init__(self):
        import usb.core, usb.util, libusb_package
        dev = usb.core.find(idVendor=0x049F, idProduct=0x505E, backend=libusb_package.get_libusb1_backend())
        if dev is None: raise SystemExit('Scope not found. Is it on, and is the rear USB cable connected?')
        try:
            i = next(i for i in dev.get_active_configuration() if i.bInterfaceClass == 0xFE and i.bInterfaceSubClass == 3)
            usb.util.claim_interface(dev, i)
        except (usb.core.USBError, NotImplementedError) as e: raise SystemExit(f'The scope cannot be opened. Does it have the WinUSB driver, and are other scope programs closed? ({e})')
        end = lambda d: next(e for e in i if usb.util.endpoint_type(e.bmAttributes) == 2 and usb.util.endpoint_direction(e.bEndpointAddress) == d)
        self.out, self.inn, self.tag = end(usb.util.ENDPOINT_OUT), end(usb.util.ENDPOINT_IN), 0
    def _msg(self, kind, n, body=b'', attr=0):
        self.tag = self.tag % 255 + 1
        p = struct.pack('<BBBxLBxxx', kind, self.tag, 255 - self.tag, n, attr) + body
        self.out.write(p + b'\0' * (-len(p) % 4), 2000)
    def send(self, text): b = text.encode() + b'\n'; self._msg(1, len(b), b, 1)
    def ask(self, text):
        self.send(text); self._msg(2, 1024); r = bytes(self.inn.read(2048, 3000)); n = struct.unpack('<L', r[4:8])[0]
        return r[12:12 + n].decode('latin1').strip('\0 \r\n')

def read(s):
    v = {'model': s.ask(MODEL + '?'), 'pcb': s.ask(PCB + '?')}; serial = s.ask(SERIAL + '?')
    if not re.fullmatch(r'DSO2[CD]1[05]', v['model']) or not re.fullmatch(r'\d{3}(\.\d{3}){7}', v['pcb']) or not serial:
        raise SystemExit(f'Unexpected answer: model {v["model"]!r}, board {v["pcb"]!r}. Nothing was changed.')
    return v, serial

def change(s, now, serial, want):
    print(f'before: {now["model"]}, board {now["pcb"]}')
    if want == now: print('Nothing to change.'); return True
    s.send(f'{MODEL}1 {want["model"]}'); time.sleep(2)
    if want['pcb'] != now['pcb']: s.send(f'{PCB} "{want["pcb"]}"'); time.sleep(2)
    got, serial2 = read(s); ok = got == want and serial2 == serial
    print(f'after:  {got["model"]}, board {got["pcb"]}'); print('OK' if ok else 'NOT AS EXPECTED. Run "show", then "restore".'); return ok

def main(what, connect=Scope):
    if what not in ('show', 'restore', 'DSO2C15', 'DSO2D15'): raise SystemExit(__doc__)
    s = connect(); now, serial = read(s); me = hashlib.sha256(serial.encode()).hexdigest()[:16]
    kept = json.loads(KEEP.read_text()) if KEEP.exists() else {}
    if what == 'show': print(f'model {now["model"]}, board {now["pcb"]}, first values kept: {"yes" if me in kept else "no"}'); print(UNPLUG); return True
    if what == 'restore':
        if me not in kept: raise SystemExit('There are no kept values for this scope. Nothing was changed.')
        want = kept[me]
    else:
        if me not in kept: kept[me] = now; KEEP.write_text(json.dumps(kept, indent=1)); print('first values kept in', KEEP.name)
        want = {'model': what, 'pcb': now['pcb'][:-1] + '1' if what == 'DSO2D15' else now['pcb']}
    ok = change(s, now, serial, want); print(UNPLUG); return ok

if __name__ == '__main__': sys.exit(0 if main(sys.argv[1] if len(sys.argv) == 2 else '') else 1)
