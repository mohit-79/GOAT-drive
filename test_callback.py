"""
Test proper CF_CALLBACK in Python
"""
import ctypes
from ctypes import wintypes
import os
import time

cldapi = ctypes.WinDLL('cldapi.dll')
HRESULT = ctypes.c_long

CF_CALLBACK_TYPE_FETCH_DATA = 0
CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2
CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF
CF_CONNECT_FLAG_NONE = 0

CF_OPERATION_TYPE_TRANSFER_DATA = 0
CF_OPERATION_TYPE_ACK_DATA = 2

# Callback prototype: void Callback(CF_CALLBACK_INFO* Info, CF_CALLBACK_PARAMETERS* Params)
CF_CALLBACK_FN = ctypes.WINFUNCTYPE(None, ctypes.c_void_p, ctypes.c_void_p)

class CF_CALLBACK_REGISTRATION(ctypes.Structure):
    _fields_ = [
        ("Type", wintypes.DWORD),
        ("Callback", ctypes.c_void_p),
    ]

class CF_CONNECTION_KEY(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_int64)]

def on_fetch_data(info_ptr, params_ptr):
    print("[*] CF_CALLBACK_TYPE_FETCH_DATA triggered!")

def on_cancel_fetch_data(info_ptr, params_ptr):
    print("[*] CF_CALLBACK_TYPE_CANCEL_FETCH_DATA triggered!")

fetch_cb = CF_CALLBACK_FN(on_fetch_data)
cancel_cb = CF_CALLBACK_FN(on_cancel_fetch_data)

callbacks = (CF_CALLBACK_REGISTRATION * 3)(
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_FETCH_DATA, ctypes.cast(fetch_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_CANCEL_FETCH_DATA, ctypes.cast(cancel_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_NONE, None)
)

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
key = CF_CONNECTION_KEY()

hr = cldapi.CfConnectSyncRoot(
    sync_root,
    callbacks,
    None,
    CF_CONNECT_FLAG_NONE,
    ctypes.byref(key)
)

print(f"[+] CfConnectSyncRoot: hr={hex(hr & 0xFFFFFFFF)}, ConnectionKey={key.Internal}")
if hr == 0:
    print("[*] Service is LIVE and listening. Testing directory listing...")
    try:
        items = os.listdir(sync_root)
        print(f"[+] SUCCESS! Directory listing ({len(items)} items):", items[:5])
    finally:
        cldapi.CfDisconnectSyncRoot(key)
        print("[+] Disconnected.")
