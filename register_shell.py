"""
Goat Drive - Phase 1 & 2: Complete Windows Shell & Storage Provider Registration
"""

import os
import sys
import winreg
import ctypes

CLSID_GOAT_DRIVE = "{7B89745C-46C1-4D69-8089-B6E7DDF0C782}"
DISPLAY_NAME = "Goat Drive"
SHELL_FOLDER_SHORTCUT_CLSID = "{0E5AAE11-A475-4c5b-AB00-C66DE400274E}"

def get_paths():
    user_home = os.path.expanduser("~")
    sync_root = os.path.join(user_home, "Goat Drive")
    base_dir = os.path.abspath(os.path.dirname(__file__))
    icon_path = os.path.join(base_dir, "goat.ico")
    if not os.path.exists(icon_path):
        icon_path = os.path.join(sync_root, "goat.ico")
    return sync_root, icon_path

def set_reg_value(key, subkey, name, val_type, value):
    with winreg.CreateKeyEx(key, subkey, 0, winreg.KEY_SET_VALUE | winreg.KEY_WOW64_64KEY) as k:
        winreg.SetValueEx(k, name, 0, val_type, value)

def register():
    sync_root, icon_path = get_paths()
    os.makedirs(sync_root, exist_ok=True)
    print(f"[+] Sync Root: {sync_root}")

    clsid_root = f"Software\\Classes\\CLSID\\{CLSID_GOAT_DRIVE}"

    # 1. Base CLSID entry (Matches OneDrive / PhoneLink exactly)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "", winreg.REG_SZ, DISPLAY_NAME)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "System.IsPinnedToNameSpaceTree", winreg.REG_DWORD, 1)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "SortOrderIndex", winreg.REG_DWORD, 66)

    # 2. DefaultIcon
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\DefaultIcon", "", winreg.REG_SZ, f"{icon_path},0")

    # 3. InProcServer32 (shell32.dll)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\InProcServer32", "", winreg.REG_EXPAND_SZ, "%SystemRoot%\\system32\\shell32.dll")

    # 4. Instance Definition - COM class {0E5AAE11-A475-4c5b-AB00-C66DE400274E}
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance", "CLSID", winreg.REG_SZ, SHELL_FOLDER_SHORTCUT_CLSID)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "Attributes", winreg.REG_DWORD, 17)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "TargetFolderPath", winreg.REG_EXPAND_SZ, sync_root)

    # 5. ShellFolder Flags (FolderValueFlags 40 = matches OneDrive standard folder flags)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "Attributes", winreg.REG_DWORD, 4034920525)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "FolderValueFlags", winreg.REG_DWORD, 40)

    # 6. Pinned to Explorer Desktop NameSpace
    namespace_key = f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Desktop\\NameSpace\\{CLSID_GOAT_DRIVE}"
    set_reg_value(winreg.HKEY_CURRENT_USER, namespace_key, "", winreg.REG_SZ, DISPLAY_NAME)

    # 7. Hide on Desktop icon area (sidebar only)
    hide_key = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel"
    set_reg_value(winreg.HKEY_CURRENT_USER, hide_key, CLSID_GOAT_DRIVE, winreg.REG_DWORD, 1)

    # 8. Register under SyncEngines\Providers for Windows Storage Provider awareness (Status column)
    sync_engine_key = "Software\\SyncEngines\\Providers\\GoatDrive"
    set_reg_value(winreg.HKEY_CURRENT_USER, sync_engine_key, "DisplayNameResource", winreg.REG_SZ, DISPLAY_NAME)
    set_reg_value(winreg.HKEY_CURRENT_USER, sync_engine_key, "IconResource", winreg.REG_SZ, f"{icon_path},0")
    set_reg_value(winreg.HKEY_CURRENT_USER, sync_engine_key, "Version", winreg.REG_SZ, "1")
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{sync_engine_key}\\Personal", "MountPoint", winreg.REG_SZ, sync_root)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{sync_engine_key}\\Personal", "LibraryType", winreg.REG_SZ, "personal")

    # 9. Broadcast Shell Notification
    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify(0x08000000, 0, None, None) # SHCNE_ASSOCCHANGED
    except Exception:
        pass

    print("[SUCCESS] Shell and Storage Provider registration complete!")

if __name__ == "__main__":
    register()
