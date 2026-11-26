"""
Goat Drive - cfapi.py: Python ctypes wrapper for Windows Cloud Filter API (cldapi.dll)
"""

import ctypes
from ctypes import wintypes
import os

cldapi = ctypes.WinDLL('cldapi.dll')
HRESULT = ctypes.c_long

# Enums
CF_HYDRATION_POLICY_PARTIAL = 0
CF_HYDRATION_POLICY_PROGRESSIVE = 1
CF_HYDRATION_POLICY_FULL = 2
CF_HYDRATION_POLICY_ALWAYS_FULL = 3

CF_HYDRATION_POLICY_MODIFIER_NONE = 0
CF_HYDRATION_POLICY_MODIFIER_VALIDATION_REQUIRED = 1
CF_HYDRATION_POLICY_MODIFIER_STREAMING_ALLOWED = 2
CF_HYDRATION_POLICY_MODIFIER_AUTO_DEHYDRATION_ALLOWED = 4

CF_POPULATION_POLICY_PARTIAL = 0
CF_POPULATION_POLICY_FULL = 1
CF_POPULATION_POLICY_ALWAYS_FULL = 2

CF_INSYNC_POLICY_NONE = 0
CF_INSYNC_POLICY_TRACK_FILE_CREATION_TIME = 1
CF_INSYNC_POLICY_TRACK_FILE_LAST_WRITE_TIME = 256

CF_PLACEHOLDER_CREATE_FLAG_NONE = 0
CF_PLACEHOLDER_CREATE_FLAG_NO_AOT_REFRESH = 1
CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC = 2
CF_PLACEHOLDER_CREATE_FLAG_DEFERRED_FLATTEN = 4
CF_PLACEHOLDER_CREATE_FLAG_ALREADY_IN_SYNC = 8

CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF
CF_CONNECT_FLAG_NONE = 0

# Structures
class FILE_BASIC_INFO(ctypes.Structure):
    _fields_ = [
        ("CreationTime", wintypes.LARGE_INTEGER),
        ("LastAccessTime", wintypes.LARGE_INTEGER),
        ("LastWriteTime", wintypes.LARGE_INTEGER),
        ("ChangeTime", wintypes.LARGE_INTEGER),
        ("FileAttributes", wintypes.DWORD),
    ]

class CF_FS_METADATA(ctypes.Structure):
    _fields_ = [
        ("BasicInfo", FILE_BASIC_INFO),
        ("FileSize", wintypes.LARGE_INTEGER),
    ]

class CF_PLACEHOLDER_CREATE_INFO(ctypes.Structure):
    _fields_ = [
        ("RelativeFileName", wintypes.LPCWSTR),
        ("FsMetadata", CF_FS_METADATA),
        ("FileIdentity", ctypes.c_void_p),
        ("FileIdentityLength", wintypes.DWORD),
        ("Flags", wintypes.DWORD),
        ("Result", HRESULT),
        ("CreateUsn", ctypes.c_int64),
    ]

class CF_HYDRATION_POLICY(ctypes.Structure):
    _fields_ = [
        ("Primary", ctypes.c_ushort),
        ("Modifier", ctypes.c_ushort),
    ]

class CF_POPULATION_POLICY(ctypes.Structure):
    _fields_ = [
        ("Primary", ctypes.c_ushort),
        ("Modifier", ctypes.c_ushort),
    ]

class CF_SYNC_POLICIES(ctypes.Structure):
    _fields_ = [
        ("StructSize", wintypes.ULONG),
        ("Hydration", CF_HYDRATION_POLICY),
        ("Population", CF_POPULATION_POLICY),
        ("InSync", wintypes.DWORD),
        ("HardLink", wintypes.DWORD),
        ("PlaceholderManagement", wintypes.DWORD),
    ]

class CF_SYNC_REGISTRATION(ctypes.Structure):
    _fields_ = [
        ("StructSize", wintypes.ULONG),
        ("ProviderName", wintypes.LPCWSTR),
        ("ProviderVersion", wintypes.LPCWSTR),
        ("SyncRootIdentity", ctypes.c_void_p),
        ("SyncRootIdentityLength", wintypes.DWORD),
        ("FileIdentity", ctypes.c_void_p),
        ("FileIdentityLength", wintypes.DWORD),
        ("ProviderId", ctypes.c_byte * 16),
    ]

class CF_CALLBACK_REGISTRATION(ctypes.Structure):
    _fields_ = [
        ("Type", wintypes.DWORD),
        ("Callback", ctypes.c_void_p),
    ]

class CF_CONNECTION_KEY(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_int64)]

# Function signatures
cldapi.CfRegisterSyncRoot.argtypes = [
    wintypes.LPCWSTR,
    ctypes.POINTER(CF_SYNC_REGISTRATION),
    ctypes.POINTER(CF_SYNC_POLICIES),
    wintypes.DWORD
]
cldapi.CfRegisterSyncRoot.restype = HRESULT

cldapi.CfUnregisterSyncRoot.argtypes = [wintypes.LPCWSTR]
cldapi.CfUnregisterSyncRoot.restype = HRESULT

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

cldapi.CfCreatePlaceholders.argtypes = [
    wintypes.LPCWSTR,
    ctypes.POINTER(CF_PLACEHOLDER_CREATE_INFO),
    wintypes.DWORD,
    wintypes.DWORD,
    ctypes.POINTER(wintypes.DWORD)
]
cldapi.CfCreatePlaceholders.restype = HRESULT


def register_sync_root(sync_root_path, provider_name="GoatDrive.SyncProvider", provider_version="1.0.0", force=False):
    os.makedirs(sync_root_path, exist_ok=True)

    if force:
        cldapi.CfUnregisterSyncRoot(sync_root_path)

    reg = CF_SYNC_REGISTRATION()
    reg.StructSize = ctypes.sizeof(CF_SYNC_REGISTRATION)
    reg.ProviderName = provider_name
    reg.ProviderVersion = provider_version
    reg.SyncRootIdentity = None
    reg.SyncRootIdentityLength = 0
    reg.FileIdentity = None
    reg.FileIdentityLength = 0

    policies = CF_SYNC_POLICIES()
    policies.StructSize = ctypes.sizeof(CF_SYNC_POLICIES)
    # Set to Partial hydration with NONE modifier (Allows Explorer to browse offline!)
    policies.Hydration.Primary = CF_HYDRATION_POLICY_PARTIAL
    policies.Hydration.Modifier = CF_HYDRATION_POLICY_MODIFIER_NONE
    policies.Population.Primary = CF_POPULATION_POLICY_ALWAYS_FULL
    policies.Population.Modifier = 0
    policies.InSync = CF_INSYNC_POLICY_TRACK_FILE_LAST_WRITE_TIME
    policies.HardLink = 0
    policies.PlaceholderManagement = 0

    hr = cldapi.CfRegisterSyncRoot(
        sync_root_path,
        ctypes.byref(reg),
        ctypes.byref(policies),
        0
    )
    if hr == 0:
        return True
    elif (hr & 0xFFFFFFFF) == 0x80070178:
        return True
    else:
        print(f"[-] CfRegisterSyncRoot returned HRESULT: {hex(hr & 0xFFFFFFFF)}")
        return False

def connect_sync_root(sync_root_path, callbacks=None):
    if callbacks is None:
        table = (CF_CALLBACK_REGISTRATION * 1)(
            CF_CALLBACK_REGISTRATION(CF_CALLBACK_TYPE_NONE, None)
        )
    else:
        table = callbacks

    key = CF_CONNECTION_KEY()
    hr = cldapi.CfConnectSyncRoot(
        sync_root_path,
        table,
        None,
        CF_CONNECT_FLAG_NONE,
        ctypes.byref(key)
    )
    if hr == 0:
        return key
    else:
        print(f"[-] CfConnectSyncRoot failed. hr={hex(hr & 0xFFFFFFFF)}")
        return None

def disconnect_sync_root(connection_key):
    if connection_key:
        cldapi.CfDisconnectSyncRoot(connection_key)

def create_placeholder(sync_root_path, relative_name, file_size, file_id=""):
    info = CF_PLACEHOLDER_CREATE_INFO()
    info.RelativeFileName = relative_name
    info.FsMetadata.FileSize = file_size
    info.FsMetadata.BasicInfo.FileAttributes = 0x20 # FILE_ATTRIBUTE_ARCHIVE
    
    id_bytes = file_id.encode('utf-8') if isinstance(file_id, str) else file_id
    c_id = (ctypes.c_char * len(id_bytes))(*id_bytes) if id_bytes else None
    info.FileIdentity = ctypes.cast(c_id, ctypes.c_void_p) if c_id else None
    info.FileIdentityLength = len(id_bytes) if id_bytes else 0
    info.Flags = CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC

    entries_processed = wintypes.DWORD(0)
    hr = cldapi.CfCreatePlaceholders(
        sync_root_path,
        ctypes.byref(info),
        1,
        0, # CF_CREATE_FLAGS_NONE
        ctypes.byref(entries_processed)
    )

    if hr == 0 and info.Result == 0:
        return True
    elif (hr & 0xFFFFFFFF) == 0x800700B7 or (info.Result & 0xFFFFFFFF) == 0x800700B7:
        return True
    else:
        print(f"[-] CfCreatePlaceholders failed for '{relative_name}'. hr={hex(hr & 0xFFFFFFFF)}, item_result={hex(info.Result & 0xFFFFFFFF)}")
        return False
