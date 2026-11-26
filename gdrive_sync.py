"""
Goat Drive - gdrive_sync.py: Google Drive Ingestion & Instant 0-byte Placeholder Generator
"""

import os
import sys
import json
import database
import cfapi

SYNC_ROOT = os.path.join(os.path.expanduser("~"), "Goat Drive")

def sanitize_filename(name):
    """Replace characters that are illegal in Windows filenames."""
    for ch in '<>:"/\\|?*':
        name = name.replace(ch, '_')
    return name.strip()

def sync_cloud_tree_to_local(nodes):
    """
    Given a list of node dictionaries, generates local directories and 0-byte placeholders.
    """
    cfapi.register_sync_root(SYNC_ROOT)

    conn_key = cfapi.connect_sync_root(SYNC_ROOT)
    if not conn_key:
        print("[-] Could not connect to Cloud Filter sync root.")
        return False

    try:
        print(f"\n[+] Hydrating full metadata tree into: {SYNC_ROOT}")
        dirs_created = 0
        files_created = 0
        files_failed = 0

        sorted_nodes = sorted(nodes, key=lambda x: (not x["is_directory"], len(x["relative_path"])))

        # 1. Create all directories
        for n in sorted_nodes:
            if n["is_directory"]:
                # Sanitize path parts
                parts = [sanitize_filename(p) for p in n["relative_path"].split(os.sep)]
                clean_rel_path = os.sep.join(parts)
                full_dir = os.path.join(SYNC_ROOT, clean_rel_path)
                os.makedirs(full_dir, exist_ok=True)
                database.upsert_node(
                    id=n["id"],
                    name=n["name"],
                    mime_type=n.get("mime_type", "application/vnd.google-apps.folder"),
                    size=0,
                    parent_id=n.get("parent_id", ""),
                    modified_time=n.get("modified_time", ""),
                    md5_checksum="",
                    relative_path=clean_rel_path,
                    is_directory=1,
                    sync_state="cloud_only"
                )
                dirs_created += 1

        # 2. Create 0-byte virtual placeholders for all files
        for n in sorted_nodes:
            if not n["is_directory"]:
                parts = [sanitize_filename(p) for p in n["relative_path"].split(os.sep)]
                clean_rel_path = os.sep.join(parts)
                file_size = int(n.get("size", 0))
                node_id = n["id"]

                full_path = os.path.join(SYNC_ROOT, clean_rel_path)
                parent_dir = os.path.dirname(full_path)
                filename = os.path.basename(full_path)

                if parent_dir and not os.path.exists(parent_dir):
                    os.makedirs(parent_dir, exist_ok=True)

                success = cfapi.create_placeholder(
                    sync_root_path=parent_dir,
                    relative_name=filename,
                    file_size=file_size,
                    file_id=node_id
                )

                database.upsert_node(
                    id=node_id,
                    name=n["name"],
                    mime_type=n.get("mime_type", "application/octet-stream"),
                    size=file_size,
                    parent_id=n.get("parent_id", ""),
                    modified_time=n.get("modified_time", ""),
                    md5_checksum=n.get("md5_checksum", ""),
                    relative_path=clean_rel_path,
                    is_directory=0,
                    sync_state="cloud_only"
                )
                if success:
                    files_created += 1
                else:
                    files_failed += 1

        print(f"\n[SUCCESS] Cloud Metadata Ingestion Complete!")
        print(f"  • Directories created: {dirs_created}")
        print(f"  • Virtual 0-byte placeholders created: {files_created}")
        print(f"  • Files failed: {files_failed}")
        print(f"  • Local disk space allocated: 0 KB")
        return True

    finally:
        cfapi.disconnect_sync_root(conn_key)

def live_google_drive_sync(credentials_file="credentials.json"):
    from google.oauth2.credentials import Credentials
    from google_auth_oauthlib.flow import InstalledAppFlow
    from googleapiclient.discovery import build
    from google.auth.transport.requests import Request

    SCOPES = ['https://www.googleapis.com/auth/drive']
    creds = None
    token_path = os.path.join(os.path.dirname(__file__), "token.json")

    if not os.path.exists(credentials_file):
        alt_path = credentials_file + ".json"
        if os.path.exists(alt_path):
            credentials_file = alt_path

    if os.path.exists(token_path):
        creds = Credentials.from_authorized_user_file(token_path, SCOPES)
    if not creds or not creds.valid:
        if creds and creds.expired and creds.refresh_token:
            creds.refresh(Request())
        else:
            if not os.path.exists(credentials_file):
                print(f"[!] Neither {credentials_file} nor {credentials_file}.json was found.")
                return False
            flow = InstalledAppFlow.from_client_secrets_file(credentials_file, SCOPES)
            creds = flow.run_local_server(port=0)
        with open(token_path, 'w') as token:
            token.write(creds.to_json())

    service = build('drive', 'v3', credentials=creds)
    print("\n[+] Connected to Google Drive API v3. Ingesting remote files...")

    query = "trashed = false"
    fields = "nextPageToken, files(id, name, mimeType, size, parents, modifiedTime, md5Checksum)"
    page_token = None
    all_files = []

    while True:
        results = service.files().list(q=query, spaces='drive', fields=fields, pageToken=page_token).execute()
        items = results.get('files', [])
        all_files.extend(items)
        page_token = results.get('nextPageToken', None)
        if not page_token:
            break

    print(f"[+] Retrieved {len(all_files)} total items from Google Drive.")

    folder_map = {f['id']: f['name'] for f in all_files if f['mimeType'] == 'application/vnd.google-apps.folder'}
    parent_map = {f['id']: f['parents'][0] if f.get('parents') else None for f in all_files}

    def resolve_path(file_id):
        parts = []
        cur = file_id
        while cur:
            parent = parent_map.get(cur)
            if parent and parent in folder_map:
                parts.insert(0, folder_map[parent])
                cur = parent
            else:
                break
        return os.path.join(*parts) if parts else ""

    processed_nodes = []
    for f in all_files:
        is_dir = 1 if f['mimeType'] == 'application/vnd.google-apps.folder' else 0
        folder_prefix = resolve_path(f['id'])
        rel_path = os.path.join(folder_prefix, f['name']) if folder_prefix else f['name']
        processed_nodes.append({
            "id": f['id'],
            "name": f['name'],
            "mime_type": f['mimeType'],
            "size": int(f.get('size', 0)),
            "parent_id": f.get('parents', [''])[0],
            "modified_time": f.get('modifiedTime', ''),
            "md5_checksum": f.get('md5Checksum', ''),
            "relative_path": rel_path,
            "is_directory": is_dir
        })

    return sync_cloud_tree_to_local(processed_nodes)

if __name__ == "__main__":
    live_google_drive_sync("credentials.json")
