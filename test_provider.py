"""
Test CfExecute on FetchData
"""
import ctypes
from ctypes import wintypes
import os
import sys

cldapi = ctypes.WinDLL('cldapi.dll')
HRESULT = ctypes.c_long
NTSTATUS = ctypes.c_long

CF_CALLBACK_TYPE_FETCH_DATA = 0
CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2
CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF
CF_CONNECT_FLAG_NONE = 0

CF_OPERATION_TYPE_TRANSFER_DATA = 0
CF_OPERATION_TYPE_ACK_DATA = 2

CF_CALLBACK_FN = ctypes.WINFUNCTYPE(None, ctypes.c_void_p, ctypes.c_void_p)

class CF_CONNECTION_KEY(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_int64)]

class CF_CALLBACK_REGISTRATION(ctypes.Structure):
    _fields_ = [
        ("Type", wintypes.DWORD),
        ("Callback", ctypes.c_void_p),
    ]

class CF_CALLBACK_INFO(ctypes.Structure):
    _fields_ = [
        ("StructSize", wintypes.ULONG),
        ("ConnectionKey", CF_CONNECTION_KEY),
        ("CallbackContext", ctypes.c_void_p),
        ("ProcessInfo", ctypes.c_void_p),
        ("MarkerInfo", ctypes.c_void_p),
        ("Flags", wintypes.DWORD),
        ("FileId", ctypes.c_int64),
        ("FileUsn", ctypes.c_int64),
        ("SyncRootIdentity", ctypes.c_void_p),
        ("SyncRootIdentityLength", wintypes.DWORD),
        ("FileIdentity", ctypes.c_void_p),
        ("FileIdentityLength", wintypes.DWORD),
        ("NormalizedPath", wintypes.LPCWSTR),
        ("TransferKey", ctypes.c_int64),
        ("PriorityHint", ctypes.c_ubyte),
        ("CorrelationVector", ctypes.c_void_p),
    ]

class CF_CALLBACK_FETCH_DATA(ctypes.Structure):
    _fields_ = [
        ("ParamSize", wintypes.ULONG),
        ("Flags", wintypes.DWORD),
        ("RequiredFileOffset", ctypes.c_int64),
        ("RequiredLength", ctypes.c_int64),
        ("OptionalFileOffset", ctypes.c_int64),
        ("OptionalLength", ctypes.c_int64),
        ("LastStatus", NTSTATUS),
        ("RestartResource", ctypes.c_int64),
    ]

class CF_OPERATION_INFO(ctypes.Structure):
    _fields_ = [
        ("StructSize", wintypes.ULONG),
        ("Type", wintypes.DWORD),
        ("ConnectionKey", CF_CONNECTION_KEY),
        ("TransferKey", ctypes.c_int64),
        ("CorrelationVector", ctypes.c_void_p),
        ("SyncStatus", ctypes.c_void_p),
        ("RequestKey", ctypes.c_int64),
    ]

class CF_OP_TRANSFER_DATA(ctypes.Structure):
    _fields_ = [
        ("Flags", wintypes.DWORD),
        ("CompletionStatus", NTSTATUS),
        ("Buffer", ctypes.c_void_p),
        ("Offset", ctypes.c_int64),
        ("Length", ctypes.c_int64),
    ]

class CF_OPERATION_PARAMETERS(ctypes.Structure):
    _fields_ = [
        ("ParamSize", wintypes.ULONG),
        ("TransferData", CF_OP_TRANSFER_DATA),
    ]

cldapi.CfExecute.argtypes = [
    ctypes.POINTER(CF_OPERATION_INFO),
    ctypes.POINTER(CF_OPERATION_PARAMETERS)
]
cldapi.CfExecute.restype = HRESULT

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
    try:
        info = ctypes.cast(info_ptr, ctypes.POINTER(CF_CALLBACK_INFO)).contents
        params = ctypes.cast(params_ptr, ctypes.POINTER(CF_CALLBACK_FETCH_DATA)).contents
        print(f"[*] FETCH_DATA for: {info.NormalizedPath}")
        print(f"    Offset: {params.RequiredFileOffset}, Length: {params.RequiredLength}")

        length = params.RequiredLength
        buf = (ctypes.c_char * length)()

        op_info = CF_OPERATION_INFO()
        op_info.StructSize = ctypes.sizeof(CF_OPERATION_INFO)
        op_info.Type = CF_OPERATION_TYPE_TRANSFER_DATA
        op_info.ConnectionKey = info.ConnectionKey
        op_info.TransferKey = info.TransferKey

        op_params = CF_OPERATION_PARAMETERS()
        op_params.ParamSize = ctypes.sizeof(CF_OPERATION_PARAMETERS)
        op_params.TransferData.Flags = 0
        op_params.TransferData.CompletionStatus = 0 # STATUS_SUCCESS
        op_params.TransferData.Buffer = ctypes.cast(buf, ctypes.c_void_p)
        op_params.TransferData.Offset = params.RequiredFileOffset
        op_params.TransferData.Length = length

        hr = cldapi.CfExecute(ctypes.byref(op_info), ctypes.byref(op_params))
        print(f"[*] CfExecute result: {hex(hr & 0xFFFFFFFF)}")
    except Exception as e:
        print(f"Error in on_fetch_data: {e}")

def on_cancel_fetch(info_ptr, params_ptr):
    print("[*] Cancel fetch data")

_fetch_cb = CF_CALLBACK_FN(on_fetch_data)
_cancel_cb = CF_CALLBACK_FN(on_cancel_fetch)

callbacks = (CF_CALLBACK_REGISTRATION * 3)(
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_FETCH_DATA, ctypes.cast(_fetch_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_CANCEL_FETCH_DATA, ctypes.cast(_cancel_cb, ctypes.c_void_p)),
    CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_NONE, None)
)

sync_root = os.path.expanduser("~\\Goat Drive")
key = CF_CONNECTION_KEY()

hr = cldapi.CfConnectSyncRoot(
    sync_root,
    callbacks,
    None,
    CF_CONNECT_FLAG_NONE,
    ctypes.byref(key)
)

if hr == 0:
    print(f"[SUCCESS] Connected with CfExecute handler! ConnectionKey={key.Internal}")
    print("[*] Ready for Explorer browsing. Press Ctrl+C to stop.")
    sys.stdout.flush()
    try:
        import time
        while True:
            time.sleep(1)
    except KeyboardInterrupt:
        pass
    finally:
        cldapi.CfDisconnectSyncRoot(key)
        print("Disconnected.")
else:
    print(f"Failed to connect: hr={hex(hr & 0xFFFFFFFF)}")
