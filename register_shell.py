"""
Goat Drive - Phase 1: Windows Shell Registration
Registers Goat Drive in the Windows File Explorer Navigation Pane (left sidebar).
"""

import os
import sys
import winreg
import ctypes
from ctypes import wintypes

CLSID_GOAT_DRIVE = "{7B89745C-46C1-4D69-8089-B6E7DDF0C782}"
PROVIDER_ID = "GoatDrive.SyncProvider!mohit"
DISPLAY_NAME = "Goat Drive"

# Shell notification constants
SHCNE_ASSOCCHANGED = 0x08000000
SHCNF_IDLIST = 0x0000

def get_paths():
    user_home = os.path.expanduser("~")
    sync_root = os.path.join(user_home, "Goat Drive")
    # Base directory of this repo for icon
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
    print(f"[+] Sync Root directory ready at: {sync_root}")
    print(f"[+] Icon path: {icon_path}")

    clsid_root = f"Software\\Classes\\CLSID\\{CLSID_GOAT_DRIVE}"

    # 1. Base CLSID entry
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "", winreg.REG_SZ, DISPLAY_NAME)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "System.IsPinnedToNameSpaceTree", winreg.REG_DWORD, 1)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "SortOrderIndex", winreg.REG_DWORD, 0x42)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "System.StorageProviderId", winreg.REG_SZ, PROVIDER_ID)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "InfoTip", winreg.REG_SZ, "Goat Drive - Google Drive Cloud Sync")

    # 2. DefaultIcon
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\DefaultIcon", "", winreg.REG_SZ, f"{icon_path},0")

    # 3. InProcServer32 (Points to shell32.dll for native shell folder behavior)
    shell32_path = os.path.expandvars("%SystemRoot%\\system32\\shell32.dll")
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\InProcServer32", "", winreg.REG_EXPAND_SZ, shell32_path)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\InProcServer32", "ThreadingModel", winreg.REG_SZ, "Apartment")

    # 4. Instance Definition (Folder Shortcut Instance)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance", "CLSID", winreg.REG_SZ, "{0E5AAE11-A675-4565-AB86-AE679D265280}")
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "Attributes", winreg.REG_DWORD, 0x11)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "TargetFolderPath", winreg.REG_SZ, sync_root)

    # 5. ShellFolder Flags
    # 0xf080004d: SFGAO_STORAGE | SFGAO_STREAM | SFGAO_CANLINK | SFGAO_CANRENAME | SFGAO_CANDELETE | SFGAO_HASPROPSHEET | SFGAO_DROPTARGET | SFGAO_FILESYSANCESTOR | SFGAO_FOLDER | SFGAO_FILESYSTEM | SFGAO_HASSUBFOLDER
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "Attributes", winreg.REG_DWORD, 0xf080004d)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "FolderValueFlags", winreg.REG_DWORD, 0x28)

    # 6. Pinned to Explorer Desktop NameSpace
    namespace_key = f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Desktop\\NameSpace\\{CLSID_GOAT_DRIVE}"
    set_reg_value(winreg.HKEY_CURRENT_USER, namespace_key, "", winreg.REG_SZ, DISPLAY_NAME)

    # 7. Hide on Desktop icon area (only show in Explorer left sidebar)
    hide_key = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel"
    set_reg_value(winreg.HKEY_CURRENT_USER, hide_key, CLSID_GOAT_DRIVE, winreg.REG_DWORD, 1)

    print("[+] Registry entries successfully written.")

    # 8. Broadcast Shell Change Notification so Explorer refreshes without reboot
    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, None, None)
        print("[+] Broadcasted SHCNE_ASSOCCHANGED to Windows Shell.")
    except Exception as e:
        print(f"[!] Warning: SHChangeNotify failed: {e}")

    print("\n[SUCCESS] Goat Drive is now registered in Windows File Explorer!")
    print(f"Sync Root Folder: {sync_root}")

def unregister():
    def delete_key_tree(root, subkey):
        try:
            with winreg.OpenKey(root, subkey, 0, winreg.KEY_ALL_ACCESS | winreg.KEY_WOW64_64KEY) as k:
                while True:
                    try:
                        child = winreg.EnumKey(k, 0)
                        delete_key_tree(root, f"{subkey}\\{child}")
                    except OSError:
                        break
            winreg.DeleteKey(root, subkey)
        except FileNotFoundError:
            pass
        except Exception as e:
            print(f"Error deleting {subkey}: {e}")

    # Remove Desktop NameSpace
    delete_key_tree(winreg.HKEY_CURRENT_USER, f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Desktop\\NameSpace\\{CLSID_GOAT_DRIVE}")
    
    # Remove HideDesktopIcons entry
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel", 0, winreg.KEY_SET_VALUE) as k:
            winreg.DeleteValue(k, CLSID_GOAT_DRIVE)
    except FileNotFoundError:
        pass

    # Remove CLSID
    delete_key_tree(winreg.HKEY_CURRENT_USER, f"Software\\Classes\\CLSID\\{CLSID_GOAT_DRIVE}")

    # Notify Shell
    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, None, None)
    except Exception:
        pass

    print("[+] Goat Drive unregistered from Windows File Explorer.")

if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--unregister":
        unregister()
    else:
        register()
