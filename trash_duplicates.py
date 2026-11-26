import json
import urllib.request
import urllib.parse
from collections import defaultdict

with open('token.json', 'r') as f:
    token_data = json.load(f)

# Refresh access token
data = urllib.parse.urlencode({
    'client_id': token_data['client_id'],
    'client_secret': token_data['client_secret'],
    'refresh_token': token_data['refresh_token'],
    'grant_type': 'refresh_token'
}).encode()

req = urllib.request.Request('https://oauth2.googleapis.com/token', data=data)
with urllib.request.urlopen(req) as resp:
    res = json.loads(resp.read().decode())
    access_token = res['access_token']

print("[+] Refreshed Google Drive OAuth token.")

# Fetch all items in root
params = urllib.parse.urlencode({
    'q': "'root' in parents and trashed=false",
    'fields': "files(id,name,createdTime,modifiedTime,mimeType)",
    'pageSize': 300
})
url = f"https://www.googleapis.com/drive/v3/files?{params}"

req2 = urllib.request.Request(url, headers={'Authorization': f'Bearer {access_token}'})
with urllib.request.urlopen(req2) as resp:
    data = json.loads(resp.read().decode())
    files = data.get('files', [])

grouped = defaultdict(list)
for f in files:
    grouped[f['name']].append(f)

duplicates = {k: v for k, v in grouped.items() if len(v) > 1}
print(f"[+] Found {len(duplicates)} names with multiple copies in root.")

trashed_count = 0
for name, file_list in duplicates.items():
    file_list.sort(key=lambda x: x.get('createdTime', ''))
    original = file_list[0]
    extra_copies = file_list[1:]
    print(f"\nProcessing '{name}': keeping original [{original['id']}] (created: {original.get('createdTime')})")
    
    for copy in extra_copies:
        file_id = copy['id']
        patch_url = f"https://www.googleapis.com/drive/v3/files/{file_id}"
        patch_data = json.dumps({"trashed": True}).encode()
        patch_req = urllib.request.Request(
            patch_url,
            data=patch_data,
            headers={
                'Authorization': f'Bearer {access_token}',
                'Content-Type': 'application/json'
            },
            method='PATCH'
        )
        try:
            with urllib.request.urlopen(patch_req) as r:
                print(f"  [TRASHED] Copy id: {file_id} (created: {copy.get('createdTime')})")
                trashed_count += 1
        except Exception as e:
            print(f"  [ERROR] Failed to trash copy {file_id}: {e}")

print(f"\n[+] Cleanup complete! Successfully moved {trashed_count} duplicate copies to Trash.")
