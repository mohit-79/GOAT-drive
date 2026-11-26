"""
Goat Drive - gdrive_sync.py: Google Drive Ingestion & Instant 0-byte Placeholder Generator
"""

import os
import sys
import json
import database
import cfapi

SYNC_ROOT = os.path.join(os.path.expanduser("~"), "Goat Drive")

def sync_cloud_tree_to_local(nodes):
    """
    Given a list of node dictionaries, generates local directories and 0-byte placeholders.
    """
    # 1. Register Sync Root if needed
    cfapi.register_sync_root(SYNC_ROOT)

    # 2. Connect to the Sync Root to activate the Cloud Filter communication port
    conn_key = cfapi.connect_sync_root(SYNC_ROOT)
    if not conn_key:
        print("[-] Could not connect to Cloud Filter sync root.")
        return False

    try:
        print(f"\n[+] Activating metadata tree into: {SYNC_ROOT}")
        dirs_created = 0
        files_created = 0

        # Sort so parent directories come before child directories
        sorted_nodes = sorted(nodes, key=lambda x: (not x["is_directory"], x["relative_path"]))

        # 1. Create directories first
        for n in sorted_nodes:
            if n["is_directory"]:
                full_dir = os.path.join(SYNC_ROOT, n["relative_path"])
                os.makedirs(full_dir, exist_ok=True)
                database.upsert_node(
                    id=n["id"],
                    name=n["name"],
                    mime_type=n.get("mime_type", "application/vnd.google-apps.folder"),
                    size=0,
                    parent_id=n.get("parent_id", ""),
                    modified_time=n.get("modified_time", ""),
                    md5_checksum="",
                    relative_path=n["relative_path"],
                    is_directory=1,
                    sync_state="cloud_only"
                )
                dirs_created += 1

        # 2. Create 0-byte virtual placeholders for files
        for n in sorted_nodes:
            if not n["is_directory"]:
                rel_path = n["relative_path"]
                file_size = int(n.get("size", 0))
                node_id = n["id"]

                full_path = os.path.join(SYNC_ROOT, rel_path)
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
                    relative_path=rel_path,
                    is_directory=0,
                    sync_state="cloud_only"
                )
                if success:
                    files_created += 1

        print(f"\n[SUCCESS] Cloud Metadata Ingestion Complete!")
        print(f"  • Directories created: {dirs_created}")
        print(f"  • Virtual 0-byte placeholders created: {files_created}")
        print(f"  • Local disk space allocated: 0 KB")
        return True

    finally:
        cfapi.disconnect_sync_root(conn_key)

def generate_sample_drive_tree():
    """
    Generates a realistic Google Drive sample hierarchy with nested folders,
    multi-megabyte and gigabyte sizes to demonstrate 0-byte instant population.
    """
    return [
        {"id": "folder_docs", "name": "Work Documents", "is_directory": 1, "relative_path": "Work Documents"},
        {"id": "folder_media", "name": "Media Assets", "is_directory": 1, "relative_path": "Media Assets"},
        {"id": "folder_footage", "name": "4K Footage", "is_directory": 1, "relative_path": os.path.join("Media Assets", "4K Footage")},
        {"id": "folder_personal", "name": "Personal Archive", "is_directory": 1, "relative_path": "Personal Archive"},

        {"id": "file_annual_report", "name": "Q4_Financial_Report_2026.xlsx", "size": 15 * 1024 * 1024, "is_directory": 0, "relative_path": "Q4_Financial_Report_2026.xlsx"},
        {"id": "file_roadmap", "name": "Product_Roadmap_Master.pdf", "size": 48 * 1024 * 1024, "is_directory": 0, "relative_path": "Product_Roadmap_Master.pdf"},

        {"id": "file_pitch", "name": "Investor_Pitch_Deck.pptx", "size": 180 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Work Documents", "Investor_Pitch_Deck.pptx")},
        {"id": "file_contracts", "name": "Master_Services_Agreement.docx", "size": 4 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Work Documents", "Master_Services_Agreement.docx")},

        {"id": "file_hero_img", "name": "Hero_Banner_RAW.psd", "size": 350 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Media Assets", "Hero_Banner_RAW.psd")},
        {"id": "file_logo_pkg", "name": "Branding_Assets_Full.zip", "size": 120 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Media Assets", "Branding_Assets_Full.zip")},

        {"id": "file_b_roll", "name": "Drone_Flight_4K_Reel.mp4", "size": 1500 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Media Assets", "4K Footage", "Drone_Flight_4K_Reel.mp4")},

        {"id": "file_backup", "name": "Tax_Records_Archive.zip", "size": 75 * 1024 * 1024, "is_directory": 0, "relative_path": os.path.join("Personal Archive", "Tax_Records_Archive.zip")},
    ]

def live_google_drive_sync(credentials_file="credentials.json"):
    """
    Connects to real Google Drive API via OAuth2 and ingests all user files.
    """
    from google.oauth2.credentials import Credentials
    from google_auth_oauthlib.flow import InstalledAppFlow
    from googleapiclient.discovery import build
    from google.auth.transport.requests import Request

    SCOPES = ['https://www.googleapis.com/auth/drive']
    creds = None
    token_path = os.path.join(os.path.dirname(__file__), "token.json")

    # Check for credentials.json or credentials.json.json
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
                print("[!] Please download your OAuth client credentials and save them as credentials.json")
                return False
            print(f"[+] Found OAuth configuration: {credentials_file}")
            print("[*] Opening your web browser for Google Account authentication...")
            print("[*] Please approve access in your browser to sync your Google Drive.")
            flow = InstalledAppFlow.from_client_secrets_file(credentials_file, SCOPES)
            creds = flow.run_local_server(port=0)
        with open(token_path, 'w') as token:
            token.write(creds.to_json())

    service = build('drive', 'v3', credentials=creds)
    print("\n[+] Authentication successful! Connected to Google Drive API v3.")
    print("[*] Fetching file hierarchy from Google Drive...")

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

    print(f"[+] Found {len(all_files)} total items in Google Drive.")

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
    if len(sys.argv) > 1 and sys.argv[1] == "--live":
        cred_path = sys.argv[2] if len(sys.argv) > 2 else "credentials.json"
        success = live_google_drive_sync(cred_path)
        if not success:
            nodes = generate_sample_drive_tree()
            sync_cloud_tree_to_local(nodes)
    else:
        # Default behavior: if credentials.json exists, prompt or use sample
        if os.path.exists("credentials.json") or os.path.exists("credentials.json.json"):
            print("[+] Found credentials.json. Running live Google Drive sync...")
            success = live_google_drive_sync("credentials.json")
            if not success:
                nodes = generate_sample_drive_tree()
                sync_cloud_tree_to_local(nodes)
        else:
            nodes = generate_sample_drive_tree()
            sync_cloud_tree_to_local(nodes)
