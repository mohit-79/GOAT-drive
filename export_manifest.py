"""
Export Google Drive nodes from SQLite database to manifest.tsv for GoatDaemon
"""
import database
import os
import re

def sanitize_path(rel_path):
    # sanitize each component
    parts = rel_path.replace('/', '\\').split('\\')
    sanitized_parts = []
    for p in parts:
        # replace invalid windows filename chars <>:"/\|?*
        s = re.sub(r'[<>:"/\\|?*]', '_', p).strip('. ')
        if not s:
            s = "unnamed"
        sanitized_parts.append(s)
    return '\\'.join(sanitized_parts)

def main():
    nodes = database.get_all_nodes()
    dirs = [n for n in nodes if n['is_directory']]
    files = [n for n in nodes if not n['is_directory']]

    out_file = os.path.join(os.path.dirname(__file__), "manifest.tsv")
    with open(out_file, "w", encoding="utf-8") as f:
        for d in dirs:
            clean_p = sanitize_path(d['relative_path'])
            f.write(f"DIR\t{clean_p}\t0\t{d['id']}\n")
        for file_node in files:
            clean_p = sanitize_path(file_node['relative_path'])
            size = file_node['size'] or 0
            f.write(f"FILE\t{clean_p}\t{size}\t{file_node['id']}\n")

    print(f"[+] Exported {len(dirs)} dirs and {len(files)} files to {out_file}")

if __name__ == "__main__":
    main()
