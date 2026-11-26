"""
Goat Drive - database.py: SQLite Metadata Cache
"""

import sqlite3
import os

DB_PATH = os.path.join(os.path.expanduser("~"), ".goat_drive.db")

def get_connection():
    conn = sqlite3.connect(DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn

def init_db():
    conn = get_connection()
    cursor = conn.cursor()
    cursor.execute("""
    CREATE TABLE IF NOT EXISTS nodes (
        id TEXT PRIMARY KEY,
        name TEXT NOT NULL,
        mime_type TEXT,
        size INTEGER DEFAULT 0,
        parent_id TEXT,
        modified_time TEXT,
        md5_checksum TEXT,
        relative_path TEXT NOT NULL,
        is_directory INTEGER DEFAULT 0,
        sync_state TEXT DEFAULT 'cloud_only'
    )
    """)
    cursor.execute("""
    CREATE TABLE IF NOT EXISTS meta (
        key TEXT PRIMARY KEY,
        value TEXT
    )
    """)
    conn.commit()
    conn.close()

def upsert_node(id, name, mime_type, size, parent_id, modified_time, md5_checksum, relative_path, is_directory, sync_state="cloud_only"):
    conn = get_connection()
    cursor = conn.cursor()
    cursor.execute("""
    INSERT INTO nodes (id, name, mime_type, size, parent_id, modified_time, md5_checksum, relative_path, is_directory, sync_state)
    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(id) DO UPDATE SET
        name=excluded.name,
        mime_type=excluded.mime_type,
        size=excluded.size,
        parent_id=excluded.parent_id,
        modified_time=excluded.modified_time,
        md5_checksum=excluded.md5_checksum,
        relative_path=excluded.relative_path,
        is_directory=excluded.is_directory,
        sync_state=excluded.sync_state
    """, (id, name, mime_type, size, parent_id, modified_time, md5_checksum, relative_path, is_directory, sync_state))
    conn.commit()
    conn.close()

def get_node_by_id(node_id):
    conn = get_connection()
    cursor = conn.cursor()
    cursor.execute("SELECT * FROM nodes WHERE id = ?", (node_id,))
    row = cursor.fetchone()
    conn.close()
    return dict(row) if row else None

def get_node_by_path(relative_path):
    conn = get_connection()
    cursor = conn.cursor()
    cursor.execute("SELECT * FROM nodes WHERE relative_path = ?", (relative_path,))
    row = cursor.fetchone()
    conn.close()
    return dict(row) if row else None

def get_all_nodes():
    conn = get_connection()
    cursor = conn.cursor()
    cursor.execute("SELECT * FROM nodes ORDER BY is_directory DESC, relative_path ASC")
    rows = cursor.fetchall()
    conn.close()
    return [dict(r) for r in rows]

init_db()
