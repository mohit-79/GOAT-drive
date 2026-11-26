"""
Goat Drive - goat_service.py: Native Background Cloud Files Daemon
Connects to Windows Cloud Filter (cldapi.dll) and handles hydration callbacks.
"""

import ctypes
from ctypes import wintypes
import os
import sys
import time

cldapi = ctypes.WinDLL('cldapi.dll')
HRESULT = ctypes.c_long

CF_CALLBACK_TYPE_FETCH_DATA = 0
CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2
CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF
CF_CONNECT_FLAG_NONE = 0

CF_CALLBACK_FN = ctypes.WINFUNCTYPE(None, ctypes.c_void_p, ctypes.c_void_p)

class CF_CALLBACK_REGISTRATION(ctypes.Structure):
    _fields_ = [
        ("Type", wintypes.DWORD),
        ("Callback", ctypes.c_void_p),
    ]

class CF_CONNECTION_KEY(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_int64)]

cldapi.CfConnectSyncRoot.argtypes = [
    wintypes.LPCWSTR,
    ctypes.POINTER(CF_CALLBACK_REGISTRATION),
    ctypes.c_void_p,
    wintypes.DWORD,
    ctypes.POINTER(CF_CONNECTION_KEY)
]
cldapi.CfConnectSyncRoot.restype = HRESULT

cldapi.CfDisconnectSyncRoot.argtypes = [CF_CONNECTION_KEY]
cldapi.CfDisconnectSyncRoot.restype = HRESULT

def on_fetch_data(info_ptr, params_ptr):
    print("[*] Cloud Filter: FetchData requested by Windows Shell")

def on_cancel_fetch_data(info_ptr, params_ptr):
    print("[*] Cloud Filter: CancelFetchData requested by Windows Shell")

# Keep references to ctypes callbacks to prevent garbage collection
_fetch_cb = CF_CALLBACK_FN(on_fetch_data)
_cancel_cb = CF_CALLBACK_FN(on_cancel_fetch_data)

_callbacks = (CF_CALLBACK_REGISTRATION * 3)(
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_FETCH_DATA, ctypes.cast(_fetch_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_CANCEL_FETCH_DATA, ctypes.cast(_cancel_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_NONE, None)
)

def run():
    sync_root = os.path.expanduser("~\\Goat Drive")
    conn_key = CF_CONNECTION_KEY()

    print("=" * 60)
    print("🐐 GOAT DRIVE BACKGROUND SERVICE")
    print(f"Sync Root: {sync_root}")
    print("=" * 60)

    hr = cldapi.CfConnectSyncRoot(
        sync_root,
        _callbacks,
        None,
        CF_CONNECT_FLAG_NONE,
        ctypes.byref(conn_key)
    )

    if hr != 0:
        print(f"[-] FAILED to connect Sync Root. hr={hex(hr & 0xFFFFFFFF)}")
        return

    print(f"[SUCCESS] Goat Drive is ONLINE! ConnectionKey: {conn_key.Internal}")
    print("[*] File Explorer can now open, browse, and navigate Goat Drive smoothly.")
    sys.stdout.flush()

    try:
        while True:
            time.sleep(1)
    except KeyboardInterrupt:
        print("\n[*] Stopping Goat Drive service...")
    finally:
        cldapi.CfDisconnectSyncRoot(conn_key)
        print("[+] Disconnected from Windows Cloud Filter.")

if __name__ == "__main__":
    run()
