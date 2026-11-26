"""
Goat Drive - Full Integration Test: Register, Connect, Create Placeholders, and Keep Alive
"""

import os
import sys
import time
import ctypes
from ctypes import wintypes
import cfapi
import database

SYNC_ROOT = os.path.join(os.path.expanduser("~"), "Goat Drive")

def on_fetch_data(info_ptr, params_ptr):
    print("[*] FETCH_DATA callback received from Windows kernel!")

def on_cancel_fetch(info_ptr, params_ptr):
    print("[*] CANCEL_FETCH_DATA callback received")

_fetch_cb = cfapi.CF_CALLBACK_FN(on_fetch_data) if hasattr(cfapi, 'CF_CALLBACK_FN') else None

def main():
    print("=" * 60)
    print("🐐 GOAT DRIVE FULL KERNEL INTEGRATION")
    print(f"Sync Root: {SYNC_ROOT}")
    print("=" * 60)

    # 1. Register Sync Root
    print("[1] Registering Sync Root with Windows Cloud Filter...")
    ok = cfapi.register_sync_root(SYNC_ROOT)
    print(f"    Register status: {ok}")

    # 2. Connect Sync Root
    print("[2] Connecting to Windows Cloud Filter driver...")
    conn_key = cfapi.connect_sync_root(SYNC_ROOT)
    if not conn_key:
        print("[-] FAILED: Could not connect to sync root.")
        return

    print(f"[+] Connected! ConnectionKey: {conn_key.Internal}")

    # 3. Create placeholders from database
    nodes = database.get_all_nodes()
    files = [n for n in nodes if not n['is_directory']]
    print(f"[3] Creating 0-byte cloud placeholders for {len(files)} files...")

    created = 0
    for f in files:
        full_path = os.path.join(SYNC_ROOT, f['relative_path'])
        parent_dir = os.path.dirname(full_path)
        filename = os.path.basename(full_path)
        os.makedirs(parent_dir, exist_ok=True)
        if cfapi.create_placeholder(parent_dir, filename, f['size'], f['id']):
            created += 1

    print(f"[+] Successfully created {created} virtual placeholders on disk!")
    print("\n" + "=" * 60)
    print("🚀 GOAT DRIVE IS NOW LIVE AND SERVING WINDOWS FILE EXPLORER!")
    print("Status badges (Cloud Icons) are now active in File Explorer.")
    print("Keep this script running while testing File Explorer.")
    print("Press Ctrl+C to stop.")
    print("=" * 60 + "\n")
    sys.stdout.flush()

    try:
        while True:
            time.sleep(1)
    except KeyboardInterrupt:
        print("\n[*] Stopping Goat Drive...")
    finally:
        cfapi.disconnect_sync_root(conn_key)
        print("[+] Disconnected cleanly.")

if __name__ == "__main__":
    main()
