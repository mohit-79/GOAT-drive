"""
Test CfConnectSyncRoot
"""
import ctypes
from ctypes import wintypes
import os

cldapi = ctypes.WinDLL('cldapi.dll')
HRESULT = ctypes.c_long

CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF
CF_CONNECT_FLAG_NONE = 0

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

sync_root = os.path.expanduser("~\\Goat Drive")

# Table ending with CF_CALLBACK_TYPE_NONE
table = (CF_CALLBACK_REGISTRATION * 1)(
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_NONE, None)
)
connection_key = CF_CONNECTION_KEY()

hr = cldapi.CfConnectSyncRoot(
    sync_root,
    table,
    None,
    CF_CONNECT_FLAG_NONE,
    ctypes.byref(connection_key)
)

print(f"CfConnectSyncRoot: hr={hex(hr & 0xFFFFFFFF)}, key={connection_key.Internal}")

if hr == 0:
    try:
        # Now try creating directory
        test_dir = os.path.join(sync_root, "Work Documents")
        os.makedirs(test_dir, exist_ok=True)
        print("[+] Created directory successfully while connected:", test_dir)
    finally:
        cldapi.CfDisconnectSyncRoot(connection_key)
        print("[+] Disconnected Sync Root cleanly.")
