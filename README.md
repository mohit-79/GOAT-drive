# 🐐 Goat Drive

> **The Native Windows Cloud Filter Integration for Google Drive that looks, feels, and operates just like Microsoft OneDrive.**

Built directly on top of Microsoft's native Windows Cloud Filter Platform (`cldapi.dll`), **Goat Drive** turns your Google Drive into a first-class citizen inside Windows File Explorer. Zero-byte placeholders, on-demand streaming hydration, sidebar integration, non-blocking uploads, and seamless multi-device folder backups—without the memory overhead or clunky interface of web clients.

---

## 🌟 Key Features

| Feature | Description |
| :--- | :--- |
| **📁 File Explorer Sidebar** | Pinned directly to the Windows Explorer navigation pane under **Goat Drive** with native status icons (☁️ online-only, 🟢 synced). |
| **☁️ Zero-Byte Placeholders** | Browse your entire multi-hundred GB Google Drive hierarchy on disk taking up **0 MB of local storage**. |
| **⚡ On-Demand Streaming Hydration** | Double-clicking a cloud file streams and hydrates its contents on the fly into native desktop applications (Word, VLC, Photoshop, Acrobat). Google Docs/Sheets are auto-converted to PDFs. |
| **🔄 In-Place Live Updates (Zero Duplicates)** | Modifying and saving files updates them directly on Google Drive in-place using Google's `PATCH` upload API, creating revisions without duplicates. |
| **📤 Non-Blocking Upload Engine** | Copy/paste any file or deeply nested folder into Goat Drive. It uploads in the background and converts to an in-sync cloud placeholder. |
| **⚙️ OneDrive-Style Folder Backup** | Choose PC folders (`Desktop`, `Documents`, `Pictures`, or any custom game/project directory) to automatically mirror to Google Drive continuously. |
| **📥 Cloud Device Profiles & 1-Click Restore** | Backup profiles are stored in the cloud. Switch to a new PC, log in, and restore your previous PC's Desktop and custom directories with one click! |
| **📊 Dark Fluent System Tray UI** | Tray flyout displays account details, user quota (`22.7 GB of 400 GB used`), quick actions, and settings. |
| **🚀 Windows Auto-Start** | 1-click toggle directly in the tray menu to start Goat Drive silently on Windows sign-in. |
| **🧹 Native "Free Up Space" Support** | Right-click any hydrated file or folder and click native Windows **Free up space** to reclaim local storage while keeping it safe in the cloud. |

---

## 🏗️ Architecture Overview

```
                                  +---------------------------------------------+
                                  |              Google Drive API               |
                                  +---------------------------------------------+
                                      ▲ (PATCH In-place / POST Resumable / GET)
                                      │
           +--------------------------┴--------------------------+
           │                                                     │
+--------------------+                                +--------------------+
|   GoatTray.exe     | (Supervisor & UI)              |   GoatDaemon.exe   | (Engine)
|--------------------|                                |--------------------|
| • Fluent Flyout    | ──► Spawns / Manages ────────► | • cldapi.dll       |
| • Quota Monitor    |                                | • On-Demand Stream |
| • Folder Chooser   |                                | • Upload Watcher   |
| • Cloud Restore    |                                | • In-Place Updates |
| • Auto-Start       |                                | • Local Manifest   |
+--------------------+                                +--------------------+
                                                                 │
                                                                 ▼
                                                  +------------------------------+
                                                  |   C:\Users\<User>\Goat Drive  |
                                                  |   (Windows Cloud Sync Root)   |
                                                  +------------------------------+
```

* **`GoatTray.exe`**: Lightweight WinForms system tray application providing the user interface, auto-start management, folder selection, and device restore.
* **`GoatDaemon.exe`**: Background synchronization engine communicating directly with the Windows kernel filter driver (`cldflt.sys`) via `cldapi.dll`.
* **`GoogleDriveClient.cs`**: Shared Google Drive v3 API client handling OAuth token refreshes, resumable chunked uploads, recursive folder downloads, and cloud manifest storage.

---

## 🚀 Quick Setup & Installation

Goat Drive requires **no external compilers or bulky Visual Studio installations**. It builds using the standard C# compiler already built into Windows!

### Step 1: Clone the Repository
```bash
git clone https://github.com/mohit-79/GOAT-drive.git
cd GOAT-drive
```

---

### Step 2: Get Google Drive OAuth Credentials (`credentials.json`)

To allow Goat Drive to communicate with your Google Drive account:

1. **Create Project**: Go directly to [Google Cloud Console: Create Project](https://console.cloud.google.com/projectcreate), enter a project name (e.g. `My-Goat-Drive`), and click **Create**.
2. **Enable Google Drive API**: Open [Google Cloud: Enable Drive API](https://console.cloud.google.com/flows/enableapi?apiid=drive.googleapis.com) and click **Enable**.
3. **Configure OAuth Consent Screen**: Navigate to [OAuth Consent Screen](https://console.cloud.google.com/apis/credentials/consent):
   * Select **External** > click **Create**.
   * Enter an App name (e.g. `Goat Drive`) and your email address.
   * Under **Test users**, click **+ Add Users** and add your Google account email address > click **Save**.
4. **Create OAuth Client ID**: Open [Create OAuth Client ID](https://console.cloud.google.com/apis/credentials/oauthclient):
   * Application type: **Desktop app**.
   * Name: `Goat Drive Client`.
   * Click **Create**.
5. **Download Credentials**:
   * Click the **Download JSON** icon on the newly created OAuth client.
   * Rename the downloaded file to `credentials.json` and place it in the project root folder.
   *(See `credentials.example.json` for reference).*

> [!IMPORTANT]
> `credentials.json` and `token.json` are strictly ignored by `.gitignore`. Your secrets will never be committed to Git or shared.

---

### Step 3: Authenticate & Generate Token

Run the initial authentication script to sign in with your Google account via browser:

```bash
python gdrive_sync.py
```
* Your default web browser will open asking for permission to access your Google Drive.
* Grant access. Once approved, `token.json` will be saved locally.

---

### Step 4: Build & Launch

Simply run the 1-click build script:
```bat
build.bat
```

This will automatically:
1. Compile `GoatDaemon.exe` and `GoatTray.exe` using Windows' built-in .NET compiler.
2. Create a **Goat Drive** shortcut on your Desktop.
3. Launch Goat Drive in your system tray!

---

## 📖 How to Use

### 1. Accessing Your Files
Open Windows File Explorer. Click **Goat Drive** in the left sidebar navigation pane. All your Google Drive files and folders will appear instantly as 0-byte placeholders.

### 2. Opening & Editing Files
Double-click any file. Windows fetches and streams the content on the fly. Edit the file in your preferred software (Word, VS Code, Excel, etc.) and hit `Ctrl + S`—Goat Drive will automatically update the file in-place on Google Drive with zero duplicates.

### 3. Automatically Backing Up Folders (Desktop, Documents, etc.)
1. Click the Goat Drive icon in your taskbar system tray.
2. Click **⚙️ Choose Folders to Sync...**
3. Check **Desktop**, **Documents**, or click **➕ Add Folder...** to select any folder on your PC (e.g. `C:\Games\nfsmw2` or `D:\Work`).
4. Click **Save & Apply**. Anything in those folders will continuously mirror to Google Drive automatically!

### 4. Moving to a New PC (1-Click Cloud Restore)
When you install Goat Drive on a new computer:
1. Right-click the Goat Drive tray icon $\rightarrow$ **📥 Restore Folders from Cloud...**
2. Select your previous computer's backup profile from the dropdown.
3. Check the folders you want to recover.
4. Click **📥 Start Download & Restore** to pull down your files and folder structure!

### 5. Freeing Up Local Disk Space
Right-click any downloaded file or folder in File Explorer and select **Free up space**. Windows will instantly clear the local storage while keeping the file available in the cloud.

---

## 🔒 Privacy & Security

* **100% Local**: All OAuth tokens, credentials, and file caches stay exclusively on your local machine.
* **Direct Connections**: All network requests communicate directly with official Google endpoints (`https://www.googleapis.com`). There are zero middleman servers or telemetry.

---

## 🤝 Contributing

Contributions, issues, and feature requests are welcome! Feel free to check the [issues page](https://github.com/mohit-79/GOAT-drive/issues).

---

## 📄 License

This project is licensed under the MIT License.
