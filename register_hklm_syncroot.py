"""
Register Goat Drive in HKLM SyncRootManager so File Explorer links the native Cloud Status column
"""
import winreg
import os
import ctypes

SID = "S-1-5-21-1488943206-1261228479-4198880437-1001"
SYNC_ROOT = os.path.join(os.path.expanduser("~"), "Goat Drive")
ICON_PATH = os.path.abspath("goat.ico")
CLSID_GOAT_DRIVE = "{7B89745C-46C1-4D69-8089-B6E7DDF0C782}"

PROVIDER_KEY = f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\SyncRootManager\\GoatDrive!{SID}!Personal"

def main():
    print(f"[+] Registering in HKLM: {PROVIDER_KEY}")
    with winreg.CreateKeyEx(winreg.HKEY_LOCAL_MACHINE, PROVIDER_KEY, 0, winreg.KEY_SET_VALUE | winreg.KEY_WOW64_64KEY) as k:
        winreg.SetValueEx(k, "DisplayNameResource", 0, winreg.REG_SZ, "Goat Drive")
        winreg.SetValueEx(k, "IconResource", 0, winreg.REG_SZ, f"{ICON_PATH},0")
        winreg.SetValueEx(k, "Flags", 0, winreg.REG_DWORD, 0x422)
        winreg.SetValueEx(k, "NamespaceCLSID", 0, winreg.REG_SZ, CLSID_GOAT_DRIVE)

    users_key = f"{PROVIDER_KEY}\\UserSyncRoots"
    with winreg.CreateKeyEx(winreg.HKEY_LOCAL_MACHINE, users_key, 0, winreg.KEY_SET_VALUE | winreg.KEY_WOW64_64KEY) as k:
        winreg.SetValueEx(k, SID, 0, winreg.REG_SZ, SYNC_ROOT)

    print("[+] Successfully registered in HKLM SyncRootManager!")

    # Broadcast shell change notify
    try:
        ctypes.windll.shell32.SHChangeNotify(0x08000000, 0, None, None) # SHCNE_ASSOCCHANGED
    except Exception:
        pass

if __name__ == "__main__":
    main()
