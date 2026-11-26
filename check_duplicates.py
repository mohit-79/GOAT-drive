import json
import urllib.request
import urllib.parse
from collections import defaultdict

with open('token.json', 'r') as f:
    token_data = json.load(f)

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

params = urllib.parse.urlencode({
    'q': "'root' in parents and trashed=false",
    'fields': "files(id,name,createdTime,modifiedTime,mimeType)",
    'pageSize': 200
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
print(f"Total duplicate file names in root: {len(duplicates)}")
for name, file_list in duplicates.items():
    print(f"\n{name} ({len(file_list)} copies):")
    # Sort by createdTime ascending so original is first
    file_list.sort(key=lambda x: x.get('createdTime', ''))
    for idx, item in enumerate(file_list):
        tag = "ORIGINAL" if idx == 0 else "DUPLICATE"
        print(f"  [{tag}] id: {item['id']}, created: {item.get('createdTime')}")
