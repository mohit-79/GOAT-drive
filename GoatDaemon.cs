using System;
using System.IO;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

public class GoatDaemon
{
    [DllImport("cldapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    public static extern int CfRegisterSyncRoot(
        string syncRootPath,
        ref CF_SYNC_REGISTRATION registration,
        ref CF_SYNC_POLICIES policies,
        uint registerFlags
    );

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfUnregisterSyncRoot(string syncRootPath);

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfConnectSyncRoot(
        [MarshalAs(UnmanagedType.LPWStr)] string syncRootPath,
        CF_CALLBACK_REGISTRATION[] callbackTable,
        IntPtr callbackContext,
        uint connectFlags,
        out CF_CONNECTION_KEY connectionKey
    );

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfDisconnectSyncRoot(CF_CONNECTION_KEY connectionKey);

    [DllImport("cldapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    public static extern int CfCreatePlaceholders(
        string baseDirectoryPath,
        [In, Out] CF_PLACEHOLDER_CREATE_INFO[] placeholderArray,
        uint placeholderCount,
        uint createFlags,
        out uint entriesProcessed
    );

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfExecute(
        ref CF_OPERATION_INFO opInfo,
        ref CF_OPERATION_PARAMETERS opParams
    );

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfConvertToPlaceholder(
        IntPtr fileHandle,
        IntPtr fileIdentity,
        uint fileIdentityLength,
        uint convertFlags,
        out long convertUsn,
        IntPtr overlapped
    );

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr hObject);

    public const uint CF_OPERATION_TYPE_TRANSFER_DATA = 0;
    public const uint CF_OPERATION_TYPE_TRANSFER_PLACEHOLDERS = 4;

    public const uint CF_CALLBACK_TYPE_FETCH_DATA = 0;
    public const uint CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2;
    public const uint CF_CALLBACK_TYPE_FETCH_PLACEHOLDERS = 3;
    public const uint CF_CALLBACK_TYPE_CANCEL_FETCH_PLACEHOLDERS = 4;
    public const uint CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF;

    public const uint CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC = 2;
    public const uint CF_CONVERT_FLAG_MARK_IN_SYNC = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CONNECTION_KEY
    {
        public long Internal;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    public delegate void CF_CALLBACK(IntPtr callbackInfo, IntPtr callbackParameters);

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CALLBACK_REGISTRATION
    {
        public uint Type;
        public IntPtr Callback;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CF_SYNC_REGISTRATION
    {
        public uint StructSize;
        public string ProviderName;
        public string ProviderVersion;
        public IntPtr SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] ProviderId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_HYDRATION_POLICY
    {
        public ushort Primary;
        public ushort Modifier;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_POPULATION_POLICY
    {
        public ushort Primary;
        public ushort Modifier;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_SYNC_POLICIES
    {
        public uint StructSize;
        public CF_HYDRATION_POLICY Hydration;
        public CF_POPULATION_POLICY Population;
        public uint InSync;
        public uint HardLink;
        public uint PlaceholderManagement;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct FILE_BASIC_INFO
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint FileAttributes;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CF_FS_METADATA
    {
        public FILE_BASIC_INFO BasicInfo;
        public long FileSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CF_PLACEHOLDER_CREATE_INFO
    {
        public string RelativeFileName;
        public CF_FS_METADATA FsMetadata;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        public uint Flags;
        public int Result;
        public long CreateUsn;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CALLBACK_INFO
    {
        public uint StructSize;
        public CF_CONNECTION_KEY ConnectionKey;
        public IntPtr CallbackContext;
        public IntPtr VolumeGuidName;
        public IntPtr VolumeDosName;
        public uint VolumeSerialNumber;
        public long SyncRootFileId;
        public IntPtr SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public long FileId;
        public long FileSize;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        public IntPtr NormalizedPath;
        public long TransferKey;
        public byte PriorityHint;
        public IntPtr CorrelationVector;
        public IntPtr ProcessInfo;
        public long RequestKey;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct CF_CALLBACK_PARAMETERS
    {
        [FieldOffset(0)]
        public uint ParamSize;

        [FieldOffset(8)]
        public uint FetchDataFlags;

        [FieldOffset(16)]
        public long RequiredFileOffset;

        [FieldOffset(24)]
        public long RequiredLength;

        [FieldOffset(32)]
        public long OptionalFileOffset;

        [FieldOffset(40)]
        public long OptionalLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_OPERATION_INFO
    {
        public uint StructSize;
        public uint Type;
        public CF_CONNECTION_KEY ConnectionKey;
        public long TransferKey;
        public IntPtr CorrelationVector;
        public IntPtr SyncStatus;
        public long RequestKey;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_OP_TRANSFER_DATA
    {
        public uint Flags;
        public int CompletionStatus;
        public IntPtr Buffer;
        public long Offset;
        public long Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_OP_TRANSFER_PLACEHOLDERS
    {
        public uint Flags;
        public int CompletionStatus;
        public long PlaceholderTotalCount;
        public IntPtr PlaceholderArray;
        public uint PlaceholderCount;
        public uint EntriesProcessed;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct CF_OPERATION_PARAMETERS
    {
        [FieldOffset(0)]
        public uint ParamSize;

        [FieldOffset(8)]
        public CF_OP_TRANSFER_DATA TransferData;

        [FieldOffset(8)]
        public CF_OP_TRANSFER_PLACEHOLDERS TransferPlaceholders;
    }

    public class SyncedFolderSettings
    {
        public bool SyncDesktop = false;
        public bool SyncDocuments = false;
        public bool SyncPictures = false;
        public List<string> CustomFolders = new List<string>();

        public static SyncedFolderSettings Load(string path)
        {
            var settings = new SyncedFolderSettings();
            if (!File.Exists(path)) return settings;

            try
            {
                string content = File.ReadAllText(path);
                if (content.IndexOf("\"desktop\": true", StringComparison.OrdinalIgnoreCase) >= 0) settings.SyncDesktop = true;
                if (content.IndexOf("\"documents\": true", StringComparison.OrdinalIgnoreCase) >= 0) settings.SyncDocuments = true;
                if (content.IndexOf("\"pictures\": true", StringComparison.OrdinalIgnoreCase) >= 0) settings.SyncPictures = true;

                var match = Regex.Match(content, "\"customFolders\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (match.Success)
                {
                    string arrayContent = match.Groups[1].Value;
                    var folderMatches = Regex.Matches(arrayContent, "\"([^\"]+)\"");
                    foreach (Match fm in folderMatches)
                    {
                        string f = fm.Groups[1].Value.Replace("\\\\", "\\");
                        if (!string.IsNullOrEmpty(f) && !settings.CustomFolders.Contains(f))
                        {
                            settings.CustomFolders.Add(f);
                        }
                    }
                }
            }
            catch {}
            return settings;
        }
    }

    private static CF_CALLBACK _fetchDataDelegate;
    private static CF_CALLBACK _cancelFetchDataDelegate;
    private static CF_CALLBACK _fetchPlaceholdersDelegate;
    private static CF_CALLBACK _cancelFetchPlaceholdersDelegate;
    private static CF_CONNECTION_KEY _connKey;
    private static GoogleDriveClient _gdriveClient;
    private static string _syncRoot;
    private static ConcurrentDictionary<string, string> _folderIdMap = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, string> _fileIdMap = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, DateTime> _fileLastSync = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> _skippedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _syncRoot = Path.Combine(userHome, "Goat Drive");

        Console.WriteLine("============================================================");
        Console.WriteLine("🐐 GOAT DRIVE: IN-PLACE SYNC & FOLDER BACKUP ENGINE");
        Console.WriteLine("Sync Root: " + _syncRoot);
        Console.WriteLine("============================================================");

        string tokenPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
        _gdriveClient = new GoogleDriveClient(tokenPath);
        _gdriveClient.GetValidToken();

        _folderIdMap[""] = "root";

        if (!Directory.Exists(_syncRoot))
        {
            Directory.CreateDirectory(_syncRoot);
        }

        CfUnregisterSyncRoot(_syncRoot);

        // 1. Register Sync Root
        var reg = new CF_SYNC_REGISTRATION
        {
            StructSize = (uint)Marshal.SizeOf(typeof(CF_SYNC_REGISTRATION)),
            ProviderName = "GoatDrive",
            ProviderVersion = "1.0.0",
            ProviderId = new byte[16]
        };

        var policies = new CF_SYNC_POLICIES
        {
            StructSize = (uint)Marshal.SizeOf(typeof(CF_SYNC_POLICIES)),
            Hydration = new CF_HYDRATION_POLICY { Primary = 0, Modifier = 0 },
            Population = new CF_POPULATION_POLICY { Primary = 3, Modifier = 0 },
            InSync = 256
        };

        int regHr = CfRegisterSyncRoot(_syncRoot, ref reg, ref policies, 0);
        Console.WriteLine("[1] CfRegisterSyncRoot: 0x" + regHr.ToString("X"));

        // 2. Connect Sync Root
        _fetchDataDelegate = OnFetchData;
        _cancelFetchDataDelegate = OnCancelFetchData;
        _fetchPlaceholdersDelegate = OnFetchPlaceholders;
        _cancelFetchPlaceholdersDelegate = OnCancelFetchPlaceholders;

        var callbacks = new CF_CALLBACK_REGISTRATION[]
        {
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_FETCH_DATA, Callback = Marshal.GetFunctionPointerForDelegate(_fetchDataDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_CANCEL_FETCH_DATA, Callback = Marshal.GetFunctionPointerForDelegate(_cancelFetchDataDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_FETCH_PLACEHOLDERS, Callback = Marshal.GetFunctionPointerForDelegate(_fetchPlaceholdersDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_CANCEL_FETCH_PLACEHOLDERS, Callback = Marshal.GetFunctionPointerForDelegate(_cancelFetchPlaceholdersDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_NONE, Callback = IntPtr.Zero }
        };

        int hr = CfConnectSyncRoot(_syncRoot, callbacks, IntPtr.Zero, 0, out _connKey);
        if (hr != 0)
        {
            Console.WriteLine("[-] CfConnectSyncRoot failed: 0x" + hr.ToString("X"));
            return;
        }

        Console.WriteLine("[2] CfConnectSyncRoot: ONLINE (ConnectionKey: " + _connKey.Internal + ")");

        // 3. Ingest existing placeholders from manifest.tsv and populate mapping
        string manifestPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "manifest.tsv");
        if (File.Exists(manifestPath))
        {
            Console.WriteLine("[3] Processing manifest.tsv...");
            string[] lines = File.ReadAllLines(manifestPath, Encoding.UTF8);
            int dirCount = 0;
            int fileCount = 0;

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 4) continue;

                if (parts[0] == "DIR")
                {
                    string relPath = parts[1];
                    string dirId = parts[3];
                    _folderIdMap[relPath] = dirId;

                    string dirPath = Path.Combine(_syncRoot, relPath);
                    if (!Directory.Exists(dirPath))
                    {
                        Directory.CreateDirectory(dirPath);
                    }
                    dirCount++;
                }
            }

            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 4) continue;

                if (parts[0] == "FILE")
                {
                    string relPath = parts[1];
                    long size;
                    long.TryParse(parts[2], out size);
                    string fileId = parts[3];

                    _fileIdMap[relPath] = fileId;

                    string fullPath = Path.Combine(_syncRoot, relPath);
                    string parentDir = Path.GetDirectoryName(fullPath);
                    string fileName = Path.GetFileName(fullPath);

                    if (File.Exists(fullPath))
                    {
                        _fileLastSync[relPath] = File.GetLastWriteTimeUtc(fullPath);
                    }
                    else
                    {
                        _fileLastSync[relPath] = DateTime.UtcNow;
                    }

                    if (!Directory.Exists(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    if (CreatePlaceholder(parentDir, fileName, size, fileId))
                    {
                        fileCount++;
                    }
                }
            }
            Console.WriteLine("[+] Loaded " + dirCount + " directories and " + fileCount + " placeholders (" + _fileIdMap.Count + " tracked files)!");
        }

        // 4. Start Background Upload & Folder Sync Scanner
        var uploadThread = new Thread(UploadScannerLoop)
        {
            IsBackground = true,
            Name = "GoatUploadScanner"
        };
        uploadThread.Start();

        Console.WriteLine("\n============================================================");
        Console.WriteLine("🚀 GOAT DRIVE ENGINE IS ACTIVE");
        Console.WriteLine("• In-place updating on edit via PATCH (0 duplicates)");
        Console.WriteLine("• Automatic backup for user-selected folders (Desktop, Documents, etc.)");
        Console.WriteLine("• Cloud Device Profile Sync enabled");
        Console.WriteLine("============================================================\n");

        var resetEvent = new ManualResetEvent(false);
        Console.CancelKeyPress += (s, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\n[*] Shutting down cleanly...");
            CfDisconnectSyncRoot(_connKey);
            resetEvent.Set();
        };

        AppDomain.CurrentDomain.ProcessExit += (s, e) =>
        {
            CfDisconnectSyncRoot(_connKey);
        };

        resetEvent.WaitOne();
    }

    private static void UploadScannerLoop()
    {
        while (true)
        {
            try
            {
                // 1. Scan primary Goat Drive sync root
                ScanDirectoryForUploads(_syncRoot, "root", _syncRoot);

                // 2. Scan external user-configured folders
                ScanExternalConfiguredFolders();

                // Idle state
                SyncStateManager.UpdateState(false, "All files up to date", "", 100, 0, 0);
            }
            catch {}
            Thread.Sleep(3000);
        }
    }

    private static void ScanExternalConfiguredFolders()
    {
        string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "synced_folders.json");
        var settings = SyncedFolderSettings.Load(settingsPath);

        if (settings.SyncDesktop)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            SyncExternalFolder("Desktop", desktop);
        }

        if (settings.SyncDocuments)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            SyncExternalFolder("Documents", docs);
        }

        if (settings.SyncPictures)
        {
            string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            SyncExternalFolder("Pictures", pics);
        }

        foreach (string customDir in settings.CustomFolders)
        {
            if (Directory.Exists(customDir))
            {
                string folderName = Path.GetFileName(customDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(folderName))
                {
                    SyncExternalFolder(folderName, customDir);
                }
            }
        }

        // Sync device profile to Google Drive cloud manifest
        UpdateCloudDeviceManifest(settings);
    }

    private static void UpdateCloudDeviceManifest(SyncedFolderSettings settings)
    {
        try
        {
            var list = new List<CloudFolderEntry>();
            string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (settings.SyncDesktop && _folderIdMap.ContainsKey("Desktop"))
            {
                list.Add(new CloudFolderEntry
                {
                    Name = "Desktop",
                    OriginalPath = Path.Combine(userHome, "Desktop"),
                    CloudFolderId = _folderIdMap["Desktop"],
                    Type = "Desktop"
                });
            }

            if (settings.SyncDocuments && _folderIdMap.ContainsKey("Documents"))
            {
                list.Add(new CloudFolderEntry
                {
                    Name = "Documents",
                    OriginalPath = Path.Combine(userHome, "Documents"),
                    CloudFolderId = _folderIdMap["Documents"],
                    Type = "Documents"
                });
            }

            if (settings.SyncPictures && _folderIdMap.ContainsKey("Pictures"))
            {
                list.Add(new CloudFolderEntry
                {
                    Name = "Pictures",
                    OriginalPath = Path.Combine(userHome, "Pictures"),
                    CloudFolderId = _folderIdMap["Pictures"],
                    Type = "Pictures"
                });
            }

            foreach (string customDir in settings.CustomFolders)
            {
                string fName = Path.GetFileName(customDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(fName) && _folderIdMap.ContainsKey(fName))
                {
                    list.Add(new CloudFolderEntry
                    {
                        Name = fName,
                        OriginalPath = customDir,
                        CloudFolderId = _folderIdMap[fName],
                        Type = "Custom"
                    });
                }
            }

            if (list.Count > 0)
            {
                CloudBackupManifestManager.SaveDeviceBackup(_gdriveClient, Environment.MachineName, list);
            }
        }
        catch {}
    }

    private static void SyncExternalFolder(string folderName, string localPath)
    {
        if (!Directory.Exists(localPath)) return;

        // Ensure cloud root folder exists
        if (!_folderIdMap.ContainsKey(folderName))
        {
            string newId = _gdriveClient.CreateFolder(folderName, "root");
            if (!string.IsNullOrEmpty(newId) && newId != "FORBIDDEN_PARENT")
            {
                _folderIdMap[folderName] = newId;
            }
            else
            {
                return;
            }
        }

        string rootFolderId = _folderIdMap[folderName];
        ScanDirectoryForUploads(localPath, rootFolderId, localPath, folderName);
    }

    private static void ScanDirectoryForUploads(string currentDir, string parentId, string baseDir, string prefix = "")
    {
        if (!Directory.Exists(currentDir)) return;

        // 1. Process directories
        string[] subDirs = Directory.GetDirectories(currentDir);
        foreach (string subDir in subDirs)
        {
            string dirName = Path.GetFileName(subDir);
            if (dirName.StartsWith(".") || dirName.StartsWith("~") || dirName.Contains(".tmp")) continue;

            string relPath = GetRelativePath(baseDir, subDir);
            string mapKey = string.IsNullOrEmpty(prefix) ? relPath : (prefix + "/" + relPath);

            if (!_folderIdMap.ContainsKey(mapKey) && !_skippedPaths.Contains(mapKey))
            {
                string parentRel = GetRelativePath(baseDir, currentDir);
                string parentMapKey = string.IsNullOrEmpty(prefix) ? parentRel : (prefix + "/" + parentRel);
                string currParentId = _folderIdMap.ContainsKey(parentMapKey) ? _folderIdMap[parentMapKey] : parentId;

                Console.WriteLine("\n[SYNC] New folder detected: " + mapKey);
                Console.WriteLine("       Creating on Google Drive (ParentId: " + currParentId + ")...");
                SyncStateManager.UpdateState(true, "Syncing folder: " + dirName, mapKey, 40, 0, 0);
                string newFolderId = _gdriveClient.CreateFolder(dirName, currParentId);

                if (!string.IsNullOrEmpty(newFolderId) && newFolderId != "FORBIDDEN_PARENT")
                {
                    _folderIdMap[mapKey] = newFolderId;
                    Console.WriteLine("[SUCCESS] Folder created on Google Drive! ID: " + newFolderId);
                    SyncStateManager.UpdateState(true, "Synced folder: " + dirName, mapKey, 100, 0, 0, "📁 Folder: " + dirName);
                }
                else
                {
                    _skippedPaths.Add(mapKey);
                }
            }

            string subParentId = _folderIdMap.ContainsKey(mapKey) ? _folderIdMap[mapKey] : parentId;
            ScanDirectoryForUploads(subDir, subParentId, baseDir, prefix);
        }

        // 2. Process files
        string[] files = Directory.GetFiles(currentDir);
        foreach (string filePath in files)
        {
            try
            {
                string fileName = Path.GetFileName(filePath);
                if (fileName.StartsWith(".") || fileName.StartsWith("~$") || fileName.EndsWith(".tmp")) continue;

                string relPath = GetRelativePath(baseDir, filePath);
                string mapKey = string.IsNullOrEmpty(prefix) ? relPath : (prefix + "/" + relPath);

                if (_skippedPaths.Contains(mapKey)) continue;

                var fi = new FileInfo(filePath);
                bool isReparsePoint = (fi.Attributes & FileAttributes.ReparsePoint) != 0;

                // Case A: File is already tracked in Google Drive
                if (_fileIdMap.ContainsKey(mapKey))
                {
                    string existingFileId = _fileIdMap[mapKey];
                    DateTime lastSync;
                    if (_fileLastSync.TryGetValue(mapKey, out lastSync))
                    {
                        // Check if file was modified locally (with 2-second tolerance)
                        if (fi.LastWriteTimeUtc > lastSync.AddSeconds(2) && !isReparsePoint && fi.Length > 0)
                        {
                            if (IsFileLocked(filePath)) continue;

                            Console.WriteLine("\n[UPDATE] File modified locally: " + mapKey);
                            Console.WriteLine("         Updating in-place on Google Drive (FileId: " + existingFileId + ")...");
                            SyncStateManager.UpdateState(true, "Updating: " + fileName, mapKey, 50, 0, 0);
                            var sw = System.Diagnostics.Stopwatch.StartNew();
                            bool ok = _gdriveClient.UpdateFile(existingFileId, filePath);
                            sw.Stop();

                            if (ok)
                            {
                                Console.WriteLine("[SUCCESS] In-place update complete in " + sw.ElapsedMilliseconds + " ms! (0 duplicates)");
                                _fileLastSync[mapKey] = fi.LastWriteTimeUtc;
                                SyncStateManager.UpdateState(true, "Updated: " + fileName, mapKey, 100, 0, 0, "🔄 Updated: " + fileName);
                            }
                        }
                    }
                    else
                    {
                        _fileLastSync[mapKey] = fi.LastWriteTimeUtc;
                    }
                }
                // Case B: Brand new file created or pasted (or placeholder moved)
                else
                {
                    string parentRel = GetRelativePath(baseDir, currentDir);
                    string parentMapKey = string.IsNullOrEmpty(prefix) ? parentRel : (prefix + "/" + parentRel);
                    string currParentId = _folderIdMap.ContainsKey(parentMapKey) ? _folderIdMap[parentMapKey] : parentId;

                    // Check if file was moved locally from another folder (e.g. into prev/)
                    string previousFileId = null;
                    string previousRelPath = null;
                    foreach (var kvp in _fileIdMap)
                    {
                        if (Path.GetFileName(kvp.Key).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                        {
                            previousFileId = kvp.Value;
                            previousRelPath = kvp.Key;
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(previousFileId))
                    {
                        string oldParentRel = Path.GetDirectoryName(previousRelPath).Replace("\\", "/");
                        string oldParentId = _folderIdMap.ContainsKey(oldParentRel) ? _folderIdMap[oldParentRel] : "root";

                        if (oldParentId != currParentId)
                        {
                            Console.WriteLine("\n[MOVE] Moved item detected: " + previousRelPath + " -> " + mapKey);
                            Console.WriteLine("       Moving on Google Drive (FileId: " + previousFileId + ")...");
                            SyncStateManager.UpdateState(true, "Moving: " + fileName, mapKey, 50, 0, 0);

                            bool moved = _gdriveClient.MoveFile(previousFileId, oldParentId, currParentId);
                            if (moved)
                            {
                                Console.WriteLine("[SUCCESS] Moved on Google Drive! (0 bytes re-uploaded)");
                                string dummy;
                                _fileIdMap.TryRemove(previousRelPath, out dummy);
                                _fileIdMap[mapKey] = previousFileId;
                                _fileLastSync[mapKey] = fi.LastWriteTimeUtc;
                                SyncStateManager.UpdateState(true, "Moved: " + fileName, mapKey, 100, 0, 0, "📦 Moved: " + fileName);
                                continue;
                            }
                        }
                    }

                    if (!isReparsePoint && fi.Length > 0)
                    {
                        if (IsFileLocked(filePath)) continue;

                        Console.WriteLine("\n[UPLOAD] New file detected: " + mapKey);
                        Console.WriteLine("         Uploading to Google Drive (" + fi.Length + " bytes)...");
                        SyncStateManager.UpdateState(true, "Uploading: " + fileName, mapKey, 20, 0, 0);

                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        string fileId = _gdriveClient.UploadFile(filePath, currParentId);
                        sw.Stop();

                        if (!string.IsNullOrEmpty(fileId) && fileId != "FORBIDDEN_PARENT")
                        {
                            Console.WriteLine("         Upload complete in " + sw.ElapsedMilliseconds + " ms! (FileId: " + fileId + ")");
                            _fileIdMap[mapKey] = fileId;
                            _fileLastSync[mapKey] = fi.LastWriteTimeUtc;
                            SyncStateManager.UpdateState(true, "Uploaded: " + fileName, mapKey, 100, 0, 0, "⬆️ Uploaded: " + fileName);

                            // Record in manifest.tsv so it is remembered permanently
                            try
                            {
                                string manifestPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "manifest.tsv");
                                File.AppendAllText(manifestPath, string.Format("FILE\t{0}\t{1}\t{2}\n", mapKey, fi.Length, fileId));
                            }
                            catch {}

                            // If inside syncRoot, convert to cloud placeholder
                            if (string.IsNullOrEmpty(prefix))
                            {
                                ConvertToCloudPlaceholder(filePath, fileId);
                            }
                        }
                        else
                        {
                            _skippedPaths.Add(mapKey);
                        }
                    }
                }
            }
            catch {}
        }
    }

    private static bool IsFileLocked(string filePath)
    {
        try
        {
            using (var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                return false;
            }
        }
        catch
        {
            return true;
        }
    }

    private static string GetRelativePath(string root, string fullPath)
    {
        if (fullPath.Length <= root.Length) return "";
        string rel = fullPath.Substring(root.Length).TrimStart('\\', '/');
        return rel;
    }

    private static void ConvertToCloudPlaceholder(string filePath, string fileId)
    {
        try
        {
            IntPtr hFile = CreateFile(
                filePath,
                0x40000000 | 0x0002 | 0x0100,
                7,
                IntPtr.Zero,
                3,
                0,
                IntPtr.Zero
            );

            if (hFile == (IntPtr)(-1)) return;

            try
            {
                byte[] idBytes = Encoding.UTF8.GetBytes(fileId);
                IntPtr idPtr = Marshal.AllocHGlobal(idBytes.Length);
                Marshal.Copy(idBytes, 0, idPtr, idBytes.Length);

                long usn;
                int hr = CfConvertToPlaceholder(hFile, idPtr, (uint)idBytes.Length, CF_CONVERT_FLAG_MARK_IN_SYNC, out usn, IntPtr.Zero);
                Marshal.FreeHGlobal(idPtr);

                if (hr == 0)
                {
                    Console.WriteLine("[SUCCESS] Converted to in-sync Cloud Placeholder!");
                }
            }
            finally
            {
                CloseHandle(hFile);
            }
        }
        catch {}
    }

    private static bool CreatePlaceholder(string parentDir, string fileName, long size, string fileId)
    {
        byte[] idBytes = Encoding.UTF8.GetBytes(fileId);
        IntPtr idPtr = Marshal.AllocHGlobal(idBytes.Length);
        Marshal.Copy(idBytes, 0, idPtr, idBytes.Length);

        try
        {
            var info = new CF_PLACEHOLDER_CREATE_INFO
            {
                RelativeFileName = fileName,
                FsMetadata = new CF_FS_METADATA
                {
                    BasicInfo = new FILE_BASIC_INFO
                    {
                        FileAttributes = 0x20
                    },
                    FileSize = size
                },
                FileIdentity = idPtr,
                FileIdentityLength = (uint)idBytes.Length,
                Flags = CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC,
                Result = 0,
                CreateUsn = 0
            };

            var placeholderArray = new CF_PLACEHOLDER_CREATE_INFO[] { info };
            uint entriesProcessed;
            int hr = CfCreatePlaceholders(parentDir, placeholderArray, 1, 0, out entriesProcessed);

            if (hr == 0 && placeholderArray[0].Result == 0) return true;
            uint uHr = (uint)hr;
            uint uRes = (uint)placeholderArray[0].Result;
            if (uHr == 0x800700B7 || uRes == 0x800700B7) return true;
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(idPtr);
        }
    }

    private static void OnFetchPlaceholders(IntPtr callbackInfoPtr, IntPtr callbackParamsPtr)
    {
        try
        {
            var info = (CF_CALLBACK_INFO)Marshal.PtrToStructure(callbackInfoPtr, typeof(CF_CALLBACK_INFO));
            var opInfo = new CF_OPERATION_INFO
            {
                StructSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_INFO)),
                Type = CF_OPERATION_TYPE_TRANSFER_PLACEHOLDERS,
                ConnectionKey = info.ConnectionKey,
                TransferKey = info.TransferKey
            };

            var opParams = new CF_OPERATION_PARAMETERS
            {
                ParamSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_PARAMETERS)),
                TransferPlaceholders = new CF_OP_TRANSFER_PLACEHOLDERS
                {
                    CompletionStatus = 0,
                    PlaceholderTotalCount = 0,
                    PlaceholderArray = IntPtr.Zero,
                    PlaceholderCount = 0,
                    EntriesProcessed = 0
                }
            };

            CfExecute(ref opInfo, ref opParams);
        }
        catch {}
    }

    private static void OnCancelFetchPlaceholders(IntPtr callbackInfoPtr, IntPtr callbackParamsPtr)
    {
    }

    private static void OnFetchData(IntPtr callbackInfoPtr, IntPtr callbackParamsPtr)
    {
        try
        {
            var info = (CF_CALLBACK_INFO)Marshal.PtrToStructure(callbackInfoPtr, typeof(CF_CALLBACK_INFO));
            string path = (info.NormalizedPath != IntPtr.Zero) ? Marshal.PtrToStringUni(info.NormalizedPath) : "";
            Console.WriteLine("\n[HYDRATION] User requested file: " + path);

            string fileId = "";
            if (info.FileIdentity != IntPtr.Zero && info.FileIdentityLength > 0)
            {
                byte[] idBytes = new byte[info.FileIdentityLength];
                Marshal.Copy(info.FileIdentity, idBytes, 0, (int)info.FileIdentityLength);
                fileId = Encoding.UTF8.GetString(idBytes);
            }

            // Fallback: look up in _fileIdMap if FileIdentity was empty
            if (string.IsNullOrEmpty(fileId) && !string.IsNullOrEmpty(path))
            {
                string cleanPath = path.TrimStart('\\', '/');
                if (_fileIdMap.ContainsKey(cleanPath))
                {
                    fileId = _fileIdMap[cleanPath];
                }
            }

            Console.WriteLine("            Downloading from Google Drive API (FileId: " + fileId + ")...");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] fileBytes = _gdriveClient.DownloadFile(fileId);
            sw.Stop();

            if (fileBytes == null)
            {
                Console.WriteLine("[-] FAILED: Could not download bytes from Google Drive.");
                var failOpInfo = new CF_OPERATION_INFO
                {
                    StructSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_INFO)),
                    Type = CF_OPERATION_TYPE_TRANSFER_DATA,
                    ConnectionKey = info.ConnectionKey,
                    TransferKey = info.TransferKey
                };
                var failParams = new CF_OPERATION_PARAMETERS
                {
                    ParamSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_PARAMETERS)),
                    TransferData = new CF_OP_TRANSFER_DATA
                    {
                        CompletionStatus = unchecked((int)0xC0000001), // STATUS_UNSUCCESSFUL
                        Buffer = IntPtr.Zero,
                        Offset = 0,
                        Length = 0
                    }
                };
                CfExecute(ref failOpInfo, ref failParams);
                return;
            }

            Console.WriteLine("            Downloaded " + fileBytes.Length + " bytes in " + sw.ElapsedMilliseconds + " ms!");

            long totalLen = fileBytes.Length;
            IntPtr buffer = (totalLen > 0) ? Marshal.AllocHGlobal((int)totalLen) : IntPtr.Zero;
            if (totalLen > 0) Marshal.Copy(fileBytes, 0, buffer, (int)totalLen);

            var opInfo = new CF_OPERATION_INFO
            {
                StructSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_INFO)),
                Type = CF_OPERATION_TYPE_TRANSFER_DATA,
                ConnectionKey = info.ConnectionKey,
                TransferKey = info.TransferKey
            };

            var opParams = new CF_OPERATION_PARAMETERS
            {
                ParamSize = (uint)Marshal.SizeOf(typeof(CF_OPERATION_PARAMETERS)),
                TransferData = new CF_OP_TRANSFER_DATA
                {
                    CompletionStatus = 0,
                    Buffer = buffer,
                    Offset = 0,
                    Length = totalLen
                }
            };

            int hr = CfExecute(ref opInfo, ref opParams);
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);

            Console.WriteLine("[SUCCESS] File hydrated into Windows filesystem! (hr: 0x" + hr.ToString("X") + ")\n");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error in OnFetchData: " + ex);
        }
    }

    private static void OnCancelFetchData(IntPtr callbackInfoPtr, IntPtr callbackParamsPtr)
    {
    }
}
