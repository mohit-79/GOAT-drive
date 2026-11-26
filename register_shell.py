"""
Goat Drive - Phase 1: Windows Shell Registration
Registers Goat Drive in the Windows File Explorer Navigation Pane (left sidebar).
"""

import os
import sys
import winreg
import ctypes
import subprocess

CLSID_GOAT_DRIVE = "{7B89745C-46C1-4D69-8089-B6E7DDF0C782}"
DISPLAY_NAME = "Goat Drive"

# Shell notification constants
SHCNE_ASSOCCHANGED = 0x08000000
SHCNE_UPDATEDIR = 0x00001000
SHCNF_IDLIST = 0x0000
SHCNF_FLUSH = 0x1000

# Critical COM Shell Folder Shortcut GUID (0E5AAE11-A475-4C5B-AB00-C66DE400274E)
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
    print(f"[+] Sync Root directory ready at: {sync_root}")
    print(f"[+] Icon path: {icon_path}")

    clsid_root = f"Software\\Classes\\CLSID\\{CLSID_GOAT_DRIVE}"

    # 1. Base CLSID entry
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "", winreg.REG_SZ, DISPLAY_NAME)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "System.IsPinnedToNameSpaceTree", winreg.REG_DWORD, 1)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "System.IsPinnedToNamespaceTree", winreg.REG_DWORD, 1)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "SortOrderIndex", winreg.REG_DWORD, 66)
    set_reg_value(winreg.HKEY_CURRENT_USER, clsid_root, "InfoTip", winreg.REG_SZ, "Goat Drive - Google Drive Cloud Sync")

    # 2. DefaultIcon
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\DefaultIcon", "", winreg.REG_SZ, f"{icon_path},0")

    # 3. InProcServer32 (Points to shell32.dll)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\InProcServer32", "", winreg.REG_EXPAND_SZ, "%SystemRoot%\\system32\\shell32.dll")

    # 4. Instance Definition - Crucial COM class: {0E5AAE11-A475-4c5b-AB00-C66DE400274E}
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance", "CLSID", winreg.REG_SZ, SHELL_FOLDER_SHORTCUT_CLSID)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "Attributes", winreg.REG_DWORD, 17)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\Instance\\InitPropertyBag", "TargetFolderPath", winreg.REG_EXPAND_SZ, sync_root)

    # 5. ShellFolder Flags (Attributes: 0xf080004d = 4034920525, FolderValueFlags: 552)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "Attributes", winreg.REG_DWORD, 4034920525)
    set_reg_value(winreg.HKEY_CURRENT_USER, f"{clsid_root}\\ShellFolder", "FolderValueFlags", winreg.REG_DWORD, 552)

    # 6. Pinned to Explorer Desktop NameSpace
    namespace_key = f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Desktop\\NameSpace\\{CLSID_GOAT_DRIVE}"
    set_reg_value(winreg.HKEY_CURRENT_USER, namespace_key, "", winreg.REG_SZ, DISPLAY_NAME)

    # 7. Hide on Desktop icon area
    hide_key = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel"
    set_reg_value(winreg.HKEY_CURRENT_USER, hide_key, CLSID_GOAT_DRIVE, winreg.REG_DWORD, 1)

    print("[+] Registry entries successfully updated with correct Shell Folder Shortcut CLSID.")

    # 8. Broadcast Shell Change Notification
    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST | SHCNF_FLUSH, None, None)
        print("[+] Broadcasted SHCNE_ASSOCCHANGED to Windows Shell.")
    except Exception as e:
        print(f"[!] Warning: SHChangeNotify failed: {e}")

    print("\n[SUCCESS] Goat Drive registration updated!")
    print(f"Target Folder: {sync_root}")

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

    delete_key_tree(winreg.HKEY_CURRENT_USER, f"Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Desktop\\NameSpace\\{CLSID_GOAT_DRIVE}")
    
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\HideDesktopIcons\\NewStartPanel", 0, winreg.KEY_SET_VALUE) as k:
            winreg.DeleteValue(k, CLSID_GOAT_DRIVE)
    except FileNotFoundError:
        pass

    delete_key_tree(winreg.HKEY_CURRENT_USER, f"Software\\Classes\\CLSID\\{CLSID_GOAT_DRIVE}")

    try:
        shell32 = ctypes.windll.shell32
        shell32.SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST | SHCNF_FLUSH, None, None)
    except Exception:
        pass

    print("[+] Goat Drive unregistered from Windows File Explorer.")

if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--unregister":
        unregister()
    else:
        register()
