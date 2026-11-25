# Goat Drive: Master Architecture & Near-Native Implementation Plan

---

## 1. Executive Summary & The "Near-Native" Philosophy

**Goat Drive** replicates Microsoft OneDrive's integration with Windows File Explorer for Google Drive.

To achieve a true "near-native" Windows experience, the application avoids user-space filesystem drivers (e.g., FUSE, WinFsp, Dokany) and user-mode clipboard/window hooking. Instead, it directly binds to the **Windows Cloud Filter subsystem (`cldapi.dll` / `cldflt.sys`)** and the **Windows Shell Storage Provider COM interfaces**—the exact same OS-level components Microsoft engineered for OneDrive.

---

## 2. Best-Possible Near-Native Solutions for Each Core Problem

### Problem 1: File Explorer Navigation Pane Integration
* **Naive / Poor Solution**: Faking a disk drive letter (`G:\`), running a shell namespace extension COM DLL that crashes `explorer.exe`, or adding shortcuts to Quick Access.
* **Best Near-Native Solution**: 
  - Register a **Sync Root** via the Windows Runtime API `Windows.Storage.Provider.StorageProviderSyncRootManager`.
  - Pair with a registered COM CLSID in `HKCU\Software\Classes\CLSID\{GUID}` with `System.IsPinnedToNameSpaceTree = 1` and `System.StorageProviderId = "GoatDrive"`.
  - **Result**: Goat Drive sits directly on the Windows 10/11 left navigation rail alongside *OneDrive* and *This PC*, with native properties, custom high-DPI SVG/ICO icons, and storage quota bars.

---

### Problem 2: Instant Multi-Device Hydration (0-Byte Placeholders)
* **Naive / Poor Solution**: Downloading all files upon login, or exposing a virtual network share with network latency for directory listings.
* **Best Near-Native Solution**: 
  - Kernel Reparse Points with Cloud Filter Tags (`IO_REPARSE_TAG_CLOUD`) via `CfCreatePlaceholders()`.
  - On login, Google Drive's directory tree is pulled in a single batch via `files.list` and written directly to disk as **0-byte sparse placeholder files**.
  - **Result**: Thousands of files and folders appear within seconds. To Explorer and all Windows applications, files report their genuine sizes, extensions, and timestamps, but take **0 bytes on disk**.

---

### Problem 3: File Explorer Freeze During Copy/Cut from Cloud
* **Naive / Poor Solution**: Blocking the I/O read thread while waiting for a single monolithic HTTP download, causing Explorer to show `(Not Responding)` and hang the desktop.
* **Best Near-Native Solution**: 
  - Kernel-mode callback registration with `CfConnectSyncRoot()` listening to `CF_CALLBACK_TYPE_FETCH_DATA`.
  - When Explorer or any application reads an unhydrated file, `cldflt.sys` traps the I/O request.
  - The Goat engine executes an HTTP Range GET (`Range: bytes={offset}-{offset + length - 1}`) against Google Drive API v3.
  - Chunks are fed directly back into kernel memory via `CfProvideData()`.
  - The engine concurrently calls `CfReportProviderProgress(TransferKey, ProviderProgressTotal, ProviderProgressCompleted)`.
  - **Result**: Explorer displays its native copy progress window ("Copying X items from Goat Drive...") updating in real time. Explorer never freezes.

---

### Problem 4: Pasting Folders Drops Nested Files (The "Empty Folder" Bug)
* **Naive / Poor Solution**: Listening to `FileSystemWatcher` / `ReadDirectoryChangesW` with a standard 64 KB buffer. When a user pastes a large folder with 500 files, the buffer overflows, notifications are dropped, and sync tries to open files while Explorer still holds write locks (`ERROR_SHARING_VIOLATION`), resulting in empty folders on Google Drive.
* **Best Near-Native Solution**:
  1. **Kernel-Driven Close Completion Callbacks**:
     Instead of user-mode directory polling, Goat registers for `CF_CALLBACK_TYPE_NOTIFY_FILE_CLOSE_COMPLETION` inside `CF_CALLBACK_REGISTRATION`.
     The Windows Cloud Filter driver (`cldflt.sys`) *itself* notifies Goat only when Explorer has **finished writing and closed** the file handle!
  2. **IOCP Fallback Crawler**:
     For newly created directory hierarchies, an I/O Completion Port (IOCP) worker schedules an asynchronous, non-blocking tree walk with write-lock backoff (exponential polling up to 2 seconds) to guarantee every file is uploaded.
  3. **Result**: Zero dropped files. Folders and nested files are uploaded completely.

---

### Problem 5: Cutting from Local Folder to Goat (Atomic Move & Safety)
* **Naive / Poor Solution**: Trying to intercept Explorer's clipboard (`CF_HDROP`) or locking source files.
* **Best Near-Native Solution**:
  - Across different drives (e.g., `D:\Downloads` to `C:\Users\Name\Goat Drive`), Windows Explorer inherently performs a Copy $\rightarrow$ Verify $\rightarrow$ Delete Source sequence.
  - Goat opens newly placed files with `FileShare.ReadWrite | FileShare.Delete` and marks the placeholder as `CF_IN_SYNC_STATE_NOT_IN_SYNC` (syncing badge).
  - Explorer receives immediate write success and safely removes the source file without lock contention.
  - When the background upload completes, Goat calls `CfSetInSyncState(..., CF_IN_SYNC_STATE_IN_SYNC)` to switch to the green checkmark.

---

### Problem 6: Native Status Badges & Modern Windows 11 Context Menus
* **Naive / Poor Solution**: Legacy shell icon overlay handlers (limited to 15 overlays globally in Windows and conflict with TortoiseGit/Dropbox).
* **Best Near-Native Solution**:
  - Implement `IStorageProviderItemPropertySource` (the modern Windows 10/11 Cloud Files badge engine).
  - Register `IExplorerCommand` for the Windows 11 Fluent Context Menu ("Always keep on this device", "Free up space").
  - "Free up space" invokes `CfDehydratePlaceholder()`, instantly stripping local data blocks and restoring the file to a 0-byte cloud placeholder.

---

## 3. Master System Architecture

```
+───────────────────────────────────────────────────────────────────────────────────+
|                           WINDOWS 11 FILE EXPLORER SHELL                          |
|                                                                                   |
|   📁 Goat Drive (Sync Root in Navigation Rail)                                    |
|   ├── 📄 roadmap.pdf       [ ☁️ Online Only  | Size: 12 MB | Disk: 0 KB ]          |
|   ├── 📁 SourceCode/       [ 🔄 Syncing Progress 42%                     ]          |
|   └── 📊 budget.xlsx       [ ✅ Hydrated     | Size: 2 MB  | Disk: 2 MB ]          |
|                                                                                   |
|   [Context Menu]: "Always keep on this device" | "Free up space"                  |
+─────────────────────────────────────────▲─────────────────────────────────────────+
                                          │ Native Kernel I/O Traps
+─────────────────────────────────────────▼─────────────────────────────────────────+
|                       WINDOWS KERNEL CLOUD FILTER (cldflt.sys)                    |
|  - Intercepts Read/Write/Open/Close                                               |
|  - Native Reparse Tag Management (IO_REPARSE_TAG_CLOUD)                           |
+─────────────────────────────────────────▲─────────────────────────────────────────+
                                          │ Win32 CldApi Interop (cldapi.dll)
+─────────────────────────────────────────▼─────────────────────────────────────────+
|                         GOAT DRIVE BACKGROUND ENGINE (.NET 8)                     |
|                                                                                   |
|   ┌─────────────────────────────────────┐  ┌──────────────────────────────────┐   |
|   │     Kernel CFAPI Callback Host      │  │    Ingestion & Lock Engine       │   |
|   │ - FETCH_DATA (HTTP Range streamer)  │  │ - NOTIFY_FILE_CLOSE_COMPLETION   │   |
|   │ - CANCEL_FETCH_DATA                 │  │ - IOCP Recursive Tree Crawler    │   |
|   │ - CfReportProviderProgress          │  │ - Write-Lock Backoff Resolver    │   |
|   └──────────────────┬──────────────────┘  └────────────────┬─────────────────┘   |
|                      │                                      │                     |
|   ┌──────────────────▼──────────────────────────────────────▼─────────────────┐   |
|   │                       Asynchronous Transfer Channels                      │   |
|   │ - Priority 1: User Hydration Requests (Immediate read)                    │   |
|   │ - Priority 2: User Pasted Files (Chunked Resumable Upload)                │   |
|   │ - Priority 3: Remote Delta Changes Sync (changes.list polling)            │   |
|   └──────────────────┬──────────────────────────────────────┬─────────────────┘   |
|                      │                                      │                     |
|   ┌──────────────────▼───────────────┐     ┌────────────────▼─────────────────┐   |
|   │     Local State Engine (SQLite)  │     │     Google Drive Adapter (v3)    │   |
|   │ - FileID <-> Local Path / USN    │     │ - OAuth2 PKCE Token Manager      │   |
|   │ - Hydration & Pin Status Cache   │     │ - 8 MB Resumable Upload Streamer │   |
|   │ - Delta Page Token Store         │     │ - HTTP Range Media Downloader    │   |
|   └──────────────────────────────────┘     └────────────────┬─────────────────┘   |
+─────────────────────────────────────────────────────────────┼─────────────────────+
                                                              │ HTTPS (REST v3)
                                                              ▼
                                                  Google Drive Cloud Storage
```

---

## 4. Finalized Implementation & Testing Plan

### Verification Protocol
For each phase:
1. The engine feature will be implemented.
2. Execution will pause, and a step-by-step test guide will be provided.
3. You will perform the manual test in Windows File Explorer and confirm success.
4. Only upon your explicit approval will the project proceed to the next phase.

---

### Phase 1: Native Shell Registration & Sync Root Setup
**Features Added**:
- Windows Storage Provider Sync Root registration (`StorageProviderSyncRootManager`).
- Registry namespace tree pinning (`System.IsPinnedToNameSpaceTree = 1`).
- Custom Goat Drive icon and quota display hooks.

#### 🛑 User Test Checkpoint 1:
1. Open Windows File Explorer (`Win + E`).
2. Verify **Goat Drive** appears in the left navigation sidebar alongside *This PC* and *OneDrive*.
3. Click **Goat Drive**; confirm it navigates to the dedicated local sync folder without errors.
4. **Sign-off**: Confirm sidebar presence.

---

### Phase 2: Instant Metadata Mirroring & Virtual 0-Byte Placeholders
**Features Added**:
- Google OAuth2 PKCE flow for desktop.
- Account tree ingestion via `files.list`.
- Bulk placeholder creation via `CfCreatePlaceholders()` with `IO_REPARSE_TAG_CLOUD`.

#### 🛑 User Test Checkpoint 2:
1. Run initial synchronization against your Google Drive.
2. Open `Goat Drive` in File Explorer.
3. Verify that all remote folders and files appear instantly.
4. Check a large file's properties:
   - Size: e.g. `250 MB`
   - Size on disk: `0 bytes`
   - Status: Blue **Cloud** icon.
5. **Sign-off**: Confirm zero-byte cloud placeholders are visible.

---

### Phase 3: Non-Blocking Hydration Engine (Read & Copy from Cloud)
**Features Added**:
- Kernel `CF_CALLBACK_TYPE_FETCH_DATA` listener.
- HTTP Range streaming from Google Drive directly into kernel memory via `CfProvideData()`.
- Real-time progress reporting to Explorer via `CfReportProviderProgress()`.

#### 🛑 User Test Checkpoint 3:
1. **Direct Open**: Double-click an online-only video or PDF. Verify it opens and the icon switches to a **Solid Green Checkmark** (Locally available).
2. **Copy to Local Disk**: Copy an unhydrated 100MB+ file from `Goat Drive` and paste it onto your local `Desktop`.
3. Verify that File Explorer displays its native progress dialog, remains responsive (no freezing), and the file on your Desktop is complete and identical.
4. **Sign-off**: Confirm streaming hydration works smoothly.

---

### Phase 4: Non-Blocking Upload Pipeline & Deep Nested Folder Paste
**Features Added**:
- Kernel `CF_CALLBACK_TYPE_NOTIFY_FILE_CLOSE_COMPLETION` listener to eliminate race conditions.
- IOCP-backed recursive tree scanner with write-lock backoff.
- 8 MB chunked Resumable Upload pipeline to Google Drive.
- Dynamic status badge updating (`CfSetInSyncState`).

#### 🛑 User Test Checkpoint 4 (The Deep Tree Integrity Test):
1. Create a test directory `DeepTreeTest` on your Desktop with 3 levels of subfolders and various files (images, documents, text files).
2. Copy `DeepTreeTest` and paste it into `Goat Drive`.
3. Verify that:
   - Explorer completes the paste immediately without locking.
   - Folders and files display the circular **Syncing** icon.
   - Every single nested file is preserved (not just folder names).
   - Once synced (green checkmarks), check Google Drive in your web browser: verify that the full nested tree structure and all files are intact.
4. **Sign-off**: Confirm nested folder pasting uploads 100% of contents.

---

### Phase 5: Cut / Move & Dehydration ("Free Up Space")
**Features Added**:
- Safe cross-volume move semantics (`FileShare.ReadWrite | FileShare.Delete`).
- Shell context menu verb: "Free up space" using `CfDehydratePlaceholder()`.
- Remote deletion sync via `CF_CALLBACK_TYPE_NOTIFY_DELETE_COMPLETION`.

#### 🛑 User Test Checkpoint 5:
1. **Cut from Local to Goat**: Cut a file from `Downloads` and paste it into `Goat Drive`. Verify it is removed from `Downloads` and uploaded to Google Drive.
2. **Cut from Goat to Local**: Cut a cloud file from `Goat Drive` and paste it to `Desktop`. Verify it hydrates to the Desktop and is deleted from Goat Drive.
3. **Free Up Space**: Right-click a hydrated file (green checkmark) in Goat Drive and select **Free up space**. Verify the file instantly reverts to a blue Cloud icon and its size on disk drops to **0 bytes**.
4. **Sign-off**: Confirm move and dehydration functionality.

---

### Phase 6: Goat Management App & System Tray Integration
**Features Added**:
- WinUI 3 desktop application with Fluent Design.
- System Tray icon showing live upload/download speed and sync status ring.
- Selective Sync interface: graphical folder picker allowing users to include/exclude Google Drive folders.

#### 🛑 User Test Checkpoint 6:
1. Open the Goat App from the System Tray.
2. Uncheck a folder in Selective Sync; verify it disappears from File Explorer while remaining safe in Google Drive.
3. Re-check the folder; verify its 0-byte placeholders re-appear in Explorer within seconds.
4. Verify pause/resume sync controls from the System Tray icon.
5. **Sign-off**: Final acceptance complete.
