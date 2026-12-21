"""Exercise real D-Bus selection, PipeWire negotiation and cropping in headless Sway."""
from ctypes import CDLL, byref, c_int, create_string_buffer

lib = CDLL(".work/lib/librecportal.so")
width, height = c_int(), c_int()
for attempt in range(2):
    status = lib.portal_open(1, byref(width), byref(height))
    print("Portal returned", status, width.value, height.value)
    assert status == 1, f"Could not get a portal frame ({status})"
    try:
        assert width.value >= 64 and height.value >= 64
        buf = create_string_buffer(64 * 64 * 4)
        assert lib.portal_copy(buf, 256, 16, 16, 64, 64) == 1
        print("ScreenCast", width.value, height.value, "BGR", buf.raw[:3].hex())
        assert buf.raw[:3] == bytes.fromhex("ff7e4c")
        assert lib.portal_copy(buf, 256, width.value, 0, 64, 64) == 0
    finally:
        lib.portal_close()
