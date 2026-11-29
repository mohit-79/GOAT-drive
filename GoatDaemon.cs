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
    private static string _manifestPath;
    private static string _settingsPath;
    private static ConcurrentDictionary<string, string> _folderIdMap = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, string> _fileIdMap = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, DateTime> _fileLastSync = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> _skippedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static ConcurrentDictionary<string, GoogleDriveClient> _accountClients = new ConcurrentDictionary<string, GoogleDriveClient>(StringComparer.OrdinalIgnoreCase);

    public static string GetAccountFolderName(AccountProfile acc)
    {
        return (!string.IsNullOrEmpty(acc.DisplayName) ? acc.DisplayName : "Account") + " (" + acc.Email + ")";
    }

    public static GoogleDriveClient GetClientForPath(string path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            string norm = path.Replace("\\", "/").Trim('/');
            foreach (var kvp in _accountClients)
            {
                if (norm.StartsWith(kvp.Key, StringComparison.OrdinalIgnoreCase) ||
                    norm.Contains("/" + kvp.Key + "/") ||
                    norm.Contains(kvp.Key))
                {
                    return kvp.Value;
                }
            }
        }
        return _gdriveClient;
    }

    public static string GetManifestForPath(string path)
    {
        string baseDir = AccountManager.GetAppBaseDir();
        if (!string.IsNullOrEmpty(path))
        {
            string norm = path.Replace("\\", "/").Trim('/');
            var allAccounts = AccountManager.LoadAccounts();
            foreach (var acc in allAccounts)
            {
                string fName = GetAccountFolderName(acc);
                if (norm.StartsWith(fName, StringComparison.OrdinalIgnoreCase) ||
                    norm.Contains(acc.Email))
                {
                    return Path.Combine(baseDir, acc.ManifestFile);
                }
            }
        }
        return _manifestPath;
    }

    private static string SanitizePathPart(string name)
    {
        if (string.IsNullOrEmpty(name)) return "unnamed";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (char c in name)
        {
            if (Array.IndexOf(invalid, c) >= 0 || c == '/' || c == '\\') sb.Append('_');
            else sb.Append(c);
        }
        string clean = sb.ToString().Trim('.', ' ');
        return string.IsNullOrEmpty(clean) ? "unnamed" : clean;
    }

    private static void PopulateInitialManifestFromCloud(GoogleDriveClient client, string manifestPath, string syncRoot)
    {
        try
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string token = client.GetValidToken();
            if (string.IsNullOrEmpty(token)) return;

            Console.WriteLine("[*] Fetching cloud catalog from Google Drive API for " + Path.GetFileName(manifestPath) + "...");
            string url = "https://www.googleapis.com/drive/v3/files?q=trashed%3Dfalse&pageSize=1000&fields=nextPageToken,files(id,name,mimeType,size,parents)";
            var allItems = new List<DriveItemInfo>();
            var parentsMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string pageToken = null;

            do
            {
                string reqUrl = url;
                if (!string.IsNullOrEmpty(pageToken)) reqUrl += "&pageToken=" + Uri.EscapeDataString(pageToken);

                var req = (HttpWebRequest)WebRequest.Create(reqUrl);
                req.Headers["Authorization"] = "Bearer " + token;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    pageToken = GoogleDriveClient.ExtractJsonValue(json, "nextPageToken");

                    var matches = Regex.Matches(json, @"\{[^{}]*""id""[^{}]*\}");
                    foreach (Match m in matches)
                    {
                        string b = m.Value;
                        string id = GoogleDriveClient.ExtractJsonValue(b, "id");
                        string name = GoogleDriveClient.ExtractJsonValue(b, "name");
                        string mime = GoogleDriveClient.ExtractJsonValue(b, "mimeType");
                        string sizeStr = GoogleDriveClient.ExtractJsonValue(b, "size");
                        long sz = 0;
                        long.TryParse(sizeStr, out sz);

                        string parent = "root";
                        var mParent = Regex.Match(b, @"""parents""\s*:\s*\[\s*""([^""]+)""");
                        if (mParent.Success) parent = mParent.Groups[1].Value;

                        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(name))
                        {
                            allItems.Add(new DriveItemInfo
                            {
                                Id = id,
                                Name = name,
                                IsFolder = (mime == "application/vnd.google-apps.folder"),
                                Size = sz
                            });
                            parentsMap[id] = parent;
                        }
                    }
                }
            } while (!string.IsNullOrEmpty(pageToken));

            if (allItems.Count == 0) return;

            var itemMap = new Dictionary<string, DriveItemInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in allItems) itemMap[item.Id] = item;

            var pathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            pathCache["root"] = "";

            Func<string, HashSet<string>, string> getRelPath = null;
            getRelPath = (itemId, visited) =>
            {
                if (visited.Contains(itemId)) return "";
                visited.Add(itemId);
                if (pathCache.ContainsKey(itemId)) return pathCache[itemId];
                if (!itemMap.ContainsKey(itemId)) return "";

                var cur = itemMap[itemId];
                string cleanName = SanitizePathPart(cur.Name);
                string parentId = parentsMap.ContainsKey(itemId) ? parentsMap[itemId] : "root";
                if (string.IsNullOrEmpty(parentId) || parentId == "root")
                {
                    pathCache[itemId] = cleanName;
                    return cleanName;
                }
                string parentRel = getRelPath(parentId, visited);
                string fullRel = !string.IsNullOrEmpty(parentRel) ? (parentRel + "/" + cleanName) : cleanName;
                pathCache[itemId] = fullRel;
                return fullRel;
            };

            var sb = new StringBuilder();
            foreach (var item in allItems)
            {
                string rel = getRelPath(item.Id, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(rel)) continue;

                if (item.IsFolder)
                {
                    sb.AppendFormat("DIR\t{0}\t0\t{1}\n", rel, item.Id);
                }
                else
                {
                    sb.AppendFormat("FILE\t{0}\t{1}\t{2}\n", rel, item.Size, item.Id);
                }
            }

            File.WriteAllText(manifestPath, sb.ToString(), Encoding.UTF8);
            Console.WriteLine("[+] Populated cloud catalog: " + allItems.Count + " items saved to " + Path.GetFileName(manifestPath));
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] PopulateInitialManifestFromCloud error: " + ex.Message);
        }
    }

    private static void EnsurePlaceholdersForAccount(AccountProfile acc, GoogleDriveClient client)
    {
        try
        {
            string baseDir = AccountManager.GetAppBaseDir();
            string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string accFolderName = GetAccountFolderName(acc);
            string accFolder = Path.Combine(userHome, "Goat Drive", accFolderName);
            if (!Directory.Exists(accFolder)) Directory.CreateDirectory(accFolder);

            string mPath = Path.Combine(baseDir, acc.ManifestFile);
            if (!File.Exists(mPath) || File.ReadAllLines(mPath).Length < 2)
            {
                PopulateInitialManifestFromCloud(client, mPath, accFolder);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] EnsurePlaceholdersForAccount error: " + ex.Message);
        }
    }

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        // Register all account drives in Windows File Explorer navigation pane
        AccountManager.RegisterAllExplorerDrives();

        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _syncRoot = Path.Combine(userHome, "Goat Drive");

        var activeAcc = AccountManager.GetActiveAccount();
        Console.WriteLine("============================================================");
        Console.WriteLine("🐐 GOAT DRIVE: IN-PLACE SYNC & FOLDER BACKUP ENGINE");
        Console.WriteLine("Active Account: " + activeAcc.DisplayName + " (" + activeAcc.Email + ")");
        Console.WriteLine("Sync Root: " + _syncRoot);
        Console.WriteLine("============================================================");

        string baseDir = AccountManager.GetAppBaseDir();
        string tokenPath = Path.Combine(baseDir, activeAcc.TokenFile);
        if (!File.Exists(tokenPath)) tokenPath = Path.Combine(baseDir, "token.json");
        _gdriveClient = new GoogleDriveClient(tokenPath);
        _gdriveClient.GetValidToken();

        _manifestPath = Path.Combine(baseDir, activeAcc.ManifestFile);
        if (!File.Exists(_manifestPath)) _manifestPath = Path.Combine(baseDir, "manifest.tsv");

        _settingsPath = Path.Combine(baseDir, activeAcc.SettingsFile);
        if (!File.Exists(_settingsPath)) _settingsPath = Path.Combine(baseDir, "synced_folders.json");

        // Populate clients for all configured accounts
        try
        {
            var allAccs = AccountManager.LoadAccounts();
            foreach (var acc in allAccs)
            {
                string tPath = Path.Combine(baseDir, acc.TokenFile);
                if (!File.Exists(tPath)) tPath = Path.Combine(baseDir, "token.json");
                var cl = new GoogleDriveClient(tPath);
                try { cl.GetValidToken(); } catch {}
                _accountClients[acc.Email] = cl;
                _accountClients[GetAccountFolderName(acc)] = cl;
            }
        }
        catch {}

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

        // Ensure directories and placeholders for all configured accounts
        try
        {
            var allAccounts = AccountManager.LoadAccounts();
            foreach (var acc in allAccounts)
            {
                GoogleDriveClient cl;
                if (!_accountClients.TryGetValue(acc.Email, out cl))
                {
                    string tPath = Path.Combine(baseDir, acc.TokenFile);
                    if (!File.Exists(tPath)) tPath = Path.Combine(baseDir, "token.json");
                    cl = new GoogleDriveClient(tPath);
                }
                EnsurePlaceholdersForAccount(acc, cl);
            }
        }
        catch {}

        // 3. Ingest existing placeholders from all accounts' manifests
        int totalDirCount = 0;
        int totalFileCount = 0;
        try
        {
            var allAccounts = AccountManager.LoadAccounts();
            foreach (var acc in allAccounts)
            {
                string mPath = Path.Combine(baseDir, acc.ManifestFile);
                if (!File.Exists(mPath)) continue;

                string accSub = GetAccountFolderName(acc);
                _folderIdMap[accSub] = "root";

                string accDir = Path.Combine(_syncRoot, accSub);
                if (!Directory.Exists(accDir)) Directory.CreateDirectory(accDir);

                Console.WriteLine("[3] Processing " + Path.GetFileName(mPath) + " for " + acc.Email + "...");
                string[] lines = File.ReadAllLines(mPath, Encoding.UTF8);

                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 4) continue;

                    if (parts[0] == "DIR")
                    {
                        string rel = parts[1].Trim('/', '\\');
                        string dirId = parts[3];
                        string mapKey = accSub + "/" + rel;
                        _folderIdMap[mapKey] = dirId;

                        if (rel.StartsWith("Desktop") || rel.StartsWith("Documents") || rel.StartsWith("Pictures")) continue;

                        string dirPath = Path.Combine(_syncRoot, accSub, rel.Replace('/', '\\'));
                        if (!Directory.Exists(dirPath))
                        {
                            Directory.CreateDirectory(dirPath);
                        }
                        totalDirCount++;
                    }
                }

                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 4) continue;

                    if (parts[0] == "FILE")
                    {
                        string rel = parts[1].Trim('/', '\\');
                        long size;
                        long.TryParse(parts[2], out size);
                        string fileId = parts[3];
                        string mapKey = accSub + "/" + rel;

                        _fileIdMap[mapKey] = fileId;

                        if (rel.StartsWith("Desktop/") || rel.StartsWith("Documents/") || rel.StartsWith("Pictures/")) continue;

                        string fullPath = Path.Combine(_syncRoot, accSub, rel.Replace('/', '\\'));
                        string parentDir = Path.GetDirectoryName(fullPath);
                        string fileName = Path.GetFileName(fullPath);

                        if (File.Exists(fullPath))
                        {
                            _fileLastSync[mapKey] = File.GetLastWriteTimeUtc(fullPath);
                        }
                        else
                        {
                            _fileLastSync[mapKey] = DateTime.UtcNow;
                        }

                        if (!Directory.Exists(parentDir)) Directory.CreateDirectory(parentDir);

                        if (CreatePlaceholder(parentDir, fileName, size, fileId))
                        {
                            totalFileCount++;
                        }
                    }
                }
            }
            Console.WriteLine("[+] Loaded " + totalDirCount + " directories and " + totalFileCount + " placeholders (" + _fileIdMap.Count + " tracked files) across all accounts!");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] Manifest ingestion error: " + ex.Message);
        }

        // Initialize event-driven FileSystemWatchers on sync root and external folders
        InitFileSystemWatchers();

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

    private enum SyncActionType
    {
        CreateFolder,
        MoveFile,
        UpdateFile,
        UploadFile,
        TrashFile
    }

    private class SyncTask
    {
        public SyncActionType Type;
        public string Name;
        public string LocalPath;
        public string MapKey;
        public string ParentMapKey;
        public string FallbackParentId;
        public string Prefix;
        public string ExistingFileId;
        public string PreviousRelPath;
        public long FileLength;
        public DateTime LastWriteTimeUtc;
    }

    public static void Log(string msg)
    {
        try
        {
            Console.WriteLine(msg);
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "daemon.log");
            File.AppendAllText(logPath, DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + "\r\n");
        }
        catch {}
    }

    private static readonly AutoResetEvent _syncTrigger = new AutoResetEvent(true);
    private static List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
    private static DateTime _lastManifestSync = DateTime.MinValue;
    private static System.Threading.Timer _debounceTimer;

    private static void InitFileSystemWatchers()
    {
        try
        {
            foreach (var w in _watchers)
            {
                try { w.EnableRaisingEvents = false; w.Dispose(); } catch {}
            }
            _watchers.Clear();

            var foldersToWatch = new List<string>();
            if (Directory.Exists(_syncRoot)) foldersToWatch.Add(_syncRoot);

            string settingsPath = _settingsPath;
            var settings = SyncedFolderSettings.Load(settingsPath);
            if (settings.SyncDesktop)
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (Directory.Exists(p) && !foldersToWatch.Contains(p)) foldersToWatch.Add(p);
            }
            if (settings.SyncDocuments)
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (Directory.Exists(p) && !foldersToWatch.Contains(p)) foldersToWatch.Add(p);
            }
            if (settings.SyncPictures)
            {
                string p = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (Directory.Exists(p) && !foldersToWatch.Contains(p)) foldersToWatch.Add(p);
            }
            foreach (string c in settings.CustomFolders)
            {
                if (Directory.Exists(c) && !foldersToWatch.Contains(c)) foldersToWatch.Add(c);
            }

            foreach (string folder in foldersToWatch)
            {
                try
                {
                    var watcher = new FileSystemWatcher(folder);
                    watcher.IncludeSubdirectories = true;
                    watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;

                    FileSystemEventHandler onFs = (s, e) => ScheduleDebouncedSync();
                    RenamedEventHandler onRen = (s, e) => ScheduleDebouncedSync();

                    watcher.Created += onFs;
                    watcher.Changed += onFs;
                    watcher.Deleted += onFs;
                    watcher.Renamed += onRen;

                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch {}
            }
            Console.WriteLine("[+] Event-driven FileSystemWatchers active on " + _watchers.Count + " folders (0% idle CPU)!");
        }
        catch (Exception ex)
        {
            Log("[-] InitFileSystemWatchers error: " + ex.Message);
        }
    }

    private static void ScheduleDebouncedSync()
    {
        if (SyncStateManager.IsPaused()) return;
        lock (_watchers)
        {
            if (_debounceTimer == null)
            {
                _debounceTimer = new System.Threading.Timer((state) =>
                {
                    _syncTrigger.Set();
                }, null, 3000, Timeout.Infinite);
            }
            else
            {
                _debounceTimer.Change(3000, Timeout.Infinite);
            }
        }
    }

    private static void UploadScannerLoop()
    {
        while (true)
        {
            try
            {
                // Wait for file system event OR 10-minute fallback (600,000 ms)
                _syncTrigger.WaitOne(600000);

                if (SyncStateManager.IsPaused())
                {
                    Thread.Sleep(2000);
                    continue;
                }

                var tasks = new List<SyncTask>();

                // 1. Collect from primary Goat Drive sync root
                CollectSyncTasks(_syncRoot, "root", _syncRoot, "", tasks);

                // 2. Collect from external user-configured folders
                CollectExternalSyncTasks(tasks);

                // 3. Collect safe local deletions / trash tasks
                CollectSafeDeletionTasks(tasks);

                if (tasks.Count > 0)
                {
                    Log("[UploadScanner] Processing " + tasks.Count + " sync tasks...");
                    int total = tasks.Count;
                    for (int i = 0; i < total; i++)
                    {
                        if (SyncStateManager.IsPaused())
                        {
                            Log("[UploadScanner] Sync paused by user. Halting remaining tasks.");
                            break;
                        }

                        var task = tasks[i];
                        int processed = i + 1;
                        int pct = (int)(((double)i / total) * 100);
                        ExecuteSyncTask(task, processed, total, pct, tasks, i);
                    }
                    Log("[UploadScanner] Completed " + total + " tasks.");
                }

                // Idle state
                if (!SyncStateManager.IsPaused())
                {
                    SyncStateManager.UpdateState(false, "All files up to date", "", 100, 0, 0, null, "SYS-IDLE", "0 KB/s", 0, 0, 0, new List<string>());
                }

                // Periodic memory compaction
                try { GC.Collect(2, GCCollectionMode.Optimized); } catch {}
            }
            catch (Exception ex)
            {
                Log("[-] UploadScannerLoop error: " + ex.Message);
            }
        }
    }

    private static void CollectExternalSyncTasks(List<SyncTask> tasks)
    {
        string settingsPath = _settingsPath;
        var settings = SyncedFolderSettings.Load(settingsPath);

        if (settings.SyncDesktop)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            CollectExternalFolderTasks("Desktop", desktop, tasks);
        }

        if (settings.SyncDocuments)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            CollectExternalFolderTasks("Documents", docs, tasks);
        }

        if (settings.SyncPictures)
        {
            string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            CollectExternalFolderTasks("Pictures", pics, tasks);
        }

        foreach (string customDir in settings.CustomFolders)
        {
            if (Directory.Exists(customDir))
            {
                string folderName = Path.GetFileName(customDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(folderName))
                {
                    CollectExternalFolderTasks(folderName, customDir, tasks);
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
            if ((DateTime.UtcNow - _lastManifestSync).TotalMinutes < 10) return;
            _lastManifestSync = DateTime.UtcNow;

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

    private static void CollectExternalFolderTasks(string folderName, string localPath, List<SyncTask> tasks)
    {
        if (!Directory.Exists(localPath)) return;

        // Ensure cloud root folder exists
        if (!_folderIdMap.ContainsKey(folderName))
        {
            string newId = _gdriveClient.CreateFolder(folderName, "root");
            if (!string.IsNullOrEmpty(newId) && newId != "FORBIDDEN_PARENT")
            {
                _folderIdMap[folderName] = newId;
                try
                {
                    string manifestPath = _manifestPath;
                    File.AppendAllText(manifestPath, string.Format("DIR\t{0}\t0\t{1}\n", folderName, newId), Encoding.UTF8);
                }
                catch {}
            }
            else
            {
                return;
            }
        }

        string rootFolderId = _folderIdMap[folderName];
        CollectSyncTasks(localPath, rootFolderId, localPath, folderName, tasks);
    }

    private static bool ShouldIgnoreDirectory(string dirPath, bool isExternal)
    {
        if (string.IsNullOrEmpty(dirPath)) return true;
        string dirName = Path.GetFileName(dirPath);
        if (string.IsNullOrEmpty(dirName)) dirName = dirPath;
        if (dirName.StartsWith(".") || dirName.StartsWith("~") || dirName.Contains(".tmp")) return true;

        string norm = "/" + dirPath.Replace('\\', '/').ToLowerInvariant() + "/";
        if (norm.Contains("/node_modules/") ||
            norm.Contains("/.git/") ||
            norm.Contains("/.vs/") ||
            norm.Contains("/.idea/") ||
            norm.Contains("/.vscode/") ||
            norm.Contains("/__pycache__/") ||
            norm.Contains("/bin/") ||
            norm.Contains("/obj/") ||
            norm.Contains("/target/") ||
            norm.Contains("/.gradle/") ||
            norm.Contains("/dist/") ||
            norm.Contains("/build/") ||
            norm.Contains("/vendor/") ||
            norm.Contains("/venv/") ||
            norm.Contains("/build-tools/") ||
            norm.Contains("/platforms/") ||
            norm.Contains("/renderscript/") ||
            norm.Contains("/.cache/") ||
            norm.Contains("/out/"))
        {
            return true;
        }

        string lower = dirName.ToLowerInvariant();
        if (lower == "node_modules" || 
            lower == ".git" || 
            lower == ".vs" || 
            lower == ".idea" || 
            lower == ".vscode" || 
            lower == "__pycache__" || 
            lower == "bin" || 
            lower == "obj" || 
            lower == "target" || 
            lower == ".gradle" || 
            lower == "dist" || 
            lower == "build" || 
            lower == "vendor" ||
            lower == "venv" ||
            lower == "build-tools" ||
            lower == "platforms" ||
            lower == "renderscript" ||
            lower == ".cache" ||
            lower == "out")
        {
            return true;
        }
        return false;
    }

    private static bool ShouldIgnoreFile(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return true;
        if (fileName.StartsWith(".") || fileName.StartsWith("~$") || fileName.EndsWith(".tmp") || fileName.EndsWith(".lock")) return true;
        string lower = fileName.ToLowerInvariant();
        if (lower == "desktop.ini" || lower == "thumbs.db" || lower == "icon\r") return true;
        return false;
    }

    private static void CollectSyncTasks(string currentDir, string parentId, string baseDir, string prefix, List<SyncTask> tasks)
    {
        if (!Directory.Exists(currentDir)) return;

        // 1. Collect directories
        string[] subDirs;
        try { subDirs = Directory.GetDirectories(currentDir); } catch { return; }
        foreach (string subDir in subDirs)
        {
            string dirName = Path.GetFileName(subDir);
            if (ShouldIgnoreDirectory(subDir, !string.IsNullOrEmpty(prefix))) continue;

            string relPath = GetRelativePath(baseDir, subDir);
            string mapKey = string.IsNullOrEmpty(prefix) ? relPath : (prefix + "/" + relPath);

            if (!_folderIdMap.ContainsKey(mapKey) && !_skippedPaths.Contains(mapKey))
            {
                string parentRel = GetRelativePath(baseDir, currentDir);
                string parentMapKey = string.IsNullOrEmpty(prefix) ? parentRel : (string.IsNullOrEmpty(parentRel) ? prefix : (prefix + "/" + parentRel));
                tasks.Add(new SyncTask
                {
                    Type = SyncActionType.CreateFolder,
                    Name = dirName,
                    LocalPath = subDir,
                    MapKey = mapKey,
                    ParentMapKey = parentMapKey,
                    FallbackParentId = parentId,
                    Prefix = prefix
                });
            }

            string subParentId = _folderIdMap.ContainsKey(mapKey) ? _folderIdMap[mapKey] : parentId;
            CollectSyncTasks(subDir, subParentId, baseDir, prefix, tasks);
        }

        // 2. Collect files
        string[] files;
        try { files = Directory.GetFiles(currentDir); } catch { return; }
        foreach (string filePath in files)
        {
            try
            {
                string fileName = Path.GetFileName(filePath);
                if (ShouldIgnoreFile(fileName)) continue;

                string relPath = GetRelativePath(baseDir, filePath);
                string mapKey = string.IsNullOrEmpty(prefix) ? relPath : (prefix + "/" + relPath);

                if (_skippedPaths.Contains(mapKey)) continue;

                var fi = new FileInfo(filePath);
                bool isReparsePoint = (fi.Attributes & FileAttributes.ReparsePoint) != 0;
                bool isExternalFolder = !string.IsNullOrEmpty(prefix);
                bool isIgnoredPlaceholder = isReparsePoint && !isExternalFolder;

                // Case A: File is already tracked in Google Drive
                if (_fileIdMap.ContainsKey(mapKey))
                {
                    string existingFileId = _fileIdMap[mapKey];
                    DateTime lastSync;
                    if (_fileLastSync.TryGetValue(mapKey, out lastSync))
                    {
                        if (fi.LastWriteTimeUtc > lastSync.AddSeconds(2) && !isIgnoredPlaceholder && fi.Length > 0)
                        {
                            if (!IsFileLocked(filePath))
                            {
                                tasks.Add(new SyncTask
                                {
                                    Type = SyncActionType.UpdateFile,
                                    Name = fileName,
                                    LocalPath = filePath,
                                    MapKey = mapKey,
                                    ExistingFileId = existingFileId,
                                    FileLength = fi.Length,
                                    LastWriteTimeUtc = fi.LastWriteTimeUtc,
                                    Prefix = prefix
                                });
                            }
                        }
                    }
                    else
                    {
                        _fileLastSync[mapKey] = fi.LastWriteTimeUtc;
                    }
                }
                // Case B: Not tracked yet
                else
                {
                    string parentRel = GetRelativePath(baseDir, currentDir);
                    string parentMapKey = string.IsNullOrEmpty(prefix) ? parentRel : (string.IsNullOrEmpty(parentRel) ? prefix : (prefix + "/" + parentRel));

                    // Check if file was moved locally (ONLY for items within Goat Drive sync root)
                    string previousFileId = null;
                    string previousRelPath = null;
                    if (string.IsNullOrEmpty(prefix))
                    {
                        foreach (var kvp in _fileIdMap)
                        {
                            if (kvp.Key.StartsWith("Desktop/") || kvp.Key.StartsWith("Desktop\\") ||
                                kvp.Key.StartsWith("Documents/") || kvp.Key.StartsWith("Documents\\") ||
                                kvp.Key.StartsWith("Pictures/") || kvp.Key.StartsWith("Pictures\\"))
                                continue;

                            if (Path.GetFileName(kvp.Key).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                            {
                                string oldFullPath = Path.Combine(_syncRoot, kvp.Key.Replace("/", "\\"));
                                if (!File.Exists(oldFullPath))
                                {
                                    previousFileId = kvp.Value;
                                    previousRelPath = kvp.Key;
                                    break;
                                }
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(previousFileId))
                    {
                        tasks.Add(new SyncTask
                        {
                            Type = SyncActionType.MoveFile,
                            Name = fileName,
                            LocalPath = filePath,
                            MapKey = mapKey,
                            ParentMapKey = parentMapKey,
                            FallbackParentId = parentId,
                            ExistingFileId = previousFileId,
                            PreviousRelPath = previousRelPath,
                            FileLength = fi.Length,
                            LastWriteTimeUtc = fi.LastWriteTimeUtc,
                            Prefix = prefix
                        });
                    }
                    else if (!isIgnoredPlaceholder && fi.Length > 0)
                    {
                        if (!IsFileLocked(filePath))
                        {
                            tasks.Add(new SyncTask
                            {
                                Type = SyncActionType.UploadFile,
                                Name = fileName,
                                LocalPath = filePath,
                                MapKey = mapKey,
                                ParentMapKey = parentMapKey,
                                FallbackParentId = parentId,
                                FileLength = fi.Length,
                                LastWriteTimeUtc = fi.LastWriteTimeUtc,
                                Prefix = prefix
                            });
                        }
                    }
                }
            }
            catch {}
        }
    }

    private static void ExecuteSyncTask(SyncTask task, int processed, int total, int currentPct, List<SyncTask> allTasks, int taskIndex)
    {
        try
        {
            string opCode = GetOpCode(task.Type);
            var client = GetClientForPath(task.LocalPath ?? task.MapKey);
            string manifestPath = GetManifestForPath(task.LocalPath ?? task.MapKey);

            switch (task.Type)
            {
                case SyncActionType.CreateFolder:
                {
                    string currParentId = _folderIdMap.ContainsKey(task.ParentMapKey) ? _folderIdMap[task.ParentMapKey] : task.FallbackParentId;
                    SyncStateManager.UpdateState(true, "[CTC-DIR] Creating folder: " + task.Name, task.MapKey, currentPct, processed, total, null, "CTC-DIR", "0 KB/s", 0, 0, 0, BuildQueuedItemsList(allTasks, taskIndex, 0));

                    string newFolderId = client.CreateFolder(task.Name, currParentId);
                    if (!string.IsNullOrEmpty(newFolderId) && newFolderId != "FORBIDDEN_PARENT")
                    {
                        _folderIdMap[task.MapKey] = newFolderId;
                        try
                        {
                            File.AppendAllText(manifestPath, string.Format("DIR\t{0}\t0\t{1}\n", task.MapKey.Replace("\\", "/"), newFolderId), Encoding.UTF8);
                        }
                        catch {}

                        int endPct = (int)(((double)processed / total) * 100);
                        SyncStateManager.UpdateState(true, "[CTC-DIR] Synced folder: " + task.Name, task.MapKey, endPct, processed, total, "[CTC-DIR] " + task.Name + " 📁", "CTC-DIR", "0 KB/s", 0, 0, 100, BuildQueuedItemsList(allTasks, taskIndex, 100));
                    }
                    else
                    {
                        _skippedPaths.Add(task.MapKey);
                    }
                    break;
                }

                case SyncActionType.MoveFile:
                {
                    string currParentId = _folderIdMap.ContainsKey(task.ParentMapKey) ? _folderIdMap[task.ParentMapKey] : task.FallbackParentId;
                    string oldParentRel = Path.GetDirectoryName(task.PreviousRelPath).Replace("\\", "/");
                    string oldParentId = _folderIdMap.ContainsKey(oldParentRel) ? _folderIdMap[oldParentRel] : "root";

                    if (oldParentId != currParentId)
                    {
                        SyncStateManager.UpdateState(true, "[CTC-MOVE] Moving: " + task.Name, task.MapKey, currentPct, processed, total, null, "CTC-MOVE", "0 KB/s", 0, 0, 0, BuildQueuedItemsList(allTasks, taskIndex, 0));
                        bool moved = client.MoveFile(task.ExistingFileId, oldParentId, currParentId);
                        if (moved)
                        {
                            int endPct = (int)(((double)processed / total) * 100);
                            SyncStateManager.UpdateState(true, "[CTC-MOVE] Moved: " + task.Name, task.MapKey, endPct, processed, total, "[CTC-MOVE] " + task.Name + " ➡️ " + task.MapKey + " 📦", "CTC-MOVE", "0 KB/s", 0, 0, 100, BuildQueuedItemsList(allTasks, taskIndex, 100));
                        }
                    }

                    // Always finalize local mapping so it is never re-processed
                    string dummy;
                    _fileIdMap.TryRemove(task.PreviousRelPath, out dummy);
                    _fileIdMap[task.MapKey] = task.ExistingFileId;
                    _fileLastSync[task.MapKey] = task.LastWriteTimeUtc;
                    UpdateManifestPath(task.PreviousRelPath, task.MapKey, task.FileLength, task.ExistingFileId);
                    break;
                }

                case SyncActionType.UpdateFile:
                {
                    DateTime lastProgUpdate = DateTime.MinValue;
                    GoogleDriveClient.TransferProgressCallback progCb = (sent, fileTotal, itemPct, speed) =>
                    {
                        var now = DateTime.UtcNow;
                        if (itemPct < 100 && (now - lastProgUpdate).TotalMilliseconds < 500) return;
                        lastProgUpdate = now;

                        SyncStateManager.UpdateState(
                            true,
                            string.Format("[PTC-EDIT] {0} ({1}% • {2})", task.Name, itemPct, speed),
                            task.MapKey,
                            currentPct,
                            processed,
                            total,
                            null,
                            "PTC-EDIT",
                            speed,
                            sent,
                            fileTotal,
                            itemPct,
                            null
                        );
                    };

                    bool ok = client.UpdateFile(task.ExistingFileId, task.LocalPath, progCb);
                    if (ok)
                    {
                        _fileLastSync[task.MapKey] = task.LastWriteTimeUtc;
                        int endPct = (int)(((double)processed / total) * 100);
                        SyncStateManager.UpdateState(true, "[PTC-EDIT] Updated: " + task.Name, task.MapKey, endPct, processed, total, "[PTC-EDIT] " + task.Name + " (" + FormatBytes(task.FileLength) + ") • 100% ✅", "PTC-EDIT", "0 KB/s", task.FileLength, task.FileLength, 100, BuildQueuedItemsList(allTasks, taskIndex, 100));
                    }
                    break;
                }

                case SyncActionType.UploadFile:
                {
                    string currParentId = _folderIdMap.ContainsKey(task.ParentMapKey) ? _folderIdMap[task.ParentMapKey] : task.FallbackParentId;
                    Log("[UPLOAD] " + task.MapKey + " (" + task.FileLength + " bytes) -> Parent: " + currParentId);

                    DateTime lastProgUpdate = DateTime.MinValue;
                    GoogleDriveClient.TransferProgressCallback progCb = (sent, fileTotal, itemPct, speed) =>
                    {
                        var now = DateTime.UtcNow;
                        if (itemPct < 100 && (now - lastProgUpdate).TotalMilliseconds < 500) return;
                        lastProgUpdate = now;

                        SyncStateManager.UpdateState(
                            true,
                            string.Format("[PTC-UP] {0} ({1}% • {2})", task.Name, itemPct, speed),
                            task.MapKey,
                            currentPct,
                            processed,
                            total,
                            null,
                            "PTC-UP",
                            speed,
                            sent,
                            fileTotal,
                            itemPct,
                            null
                        );
                    };

                    string fileId = client.UploadFile(task.LocalPath, currParentId, progCb);
                    if (!string.IsNullOrEmpty(fileId) && fileId != "FORBIDDEN_PARENT")
                    {
                        _fileIdMap[task.MapKey] = fileId;
                        _fileLastSync[task.MapKey] = task.LastWriteTimeUtc;
                        try
                        {
                            File.AppendAllText(manifestPath, string.Format("FILE\t{0}\t{1}\t{2}\n", task.MapKey, task.FileLength, fileId));
                        }
                        catch {}

                        if (string.IsNullOrEmpty(task.Prefix))
                        {
                            ConvertToCloudPlaceholder(task.LocalPath, fileId);
                        }

                        int endPct = (int)(((double)processed / total) * 100);
                        SyncStateManager.UpdateState(true, "[PTC-UP] Uploaded: " + task.Name, task.MapKey, endPct, processed, total, "[PTC-UP] " + task.Name + " (" + FormatBytes(task.FileLength) + ") • 100% ✅", "PTC-UP", "0 KB/s", task.FileLength, task.FileLength, 100, BuildQueuedItemsList(allTasks, taskIndex, 100));
                        Log("[UPLOAD-DONE] " + task.MapKey + " -> FileId: " + fileId);
                    }
                    else
                    {
                        _skippedPaths.Add(task.MapKey);
                        Log("[-] Upload skipped for: " + task.MapKey);
                    }
                    break;
                }

                case SyncActionType.TrashFile:
                {
                    SyncStateManager.UpdateState(true, "[PTC-DEL] Trashing: " + task.Name, task.MapKey, currentPct, processed, total, null, "PTC-DEL", "0 KB/s", 0, 0, 0, BuildQueuedItemsList(allTasks, taskIndex, 0));
                    Console.WriteLine("\n[TRASH] Missing local file detected: " + task.MapKey);
                    Console.WriteLine("        Moving to Google Drive Trash (FileId: " + task.ExistingFileId + ")...");
                    bool ok = client.TrashItem(task.ExistingFileId);
                    if (ok)
                    {
                        Console.WriteLine("[SUCCESS] Moved to Google Drive Trash (Recycle Bin)!");
                        int endPct = (int)(((double)processed / total) * 100);
                        SyncStateManager.UpdateState(true, "[PTC-DEL] Trashed: " + task.Name, task.MapKey, endPct, processed, total, "[PTC-DEL] " + task.Name + " 🗑️ Cloud Trash", "PTC-DEL", "0 KB/s", 0, 0, 100, BuildQueuedItemsList(allTasks, taskIndex, 100));
                    }
                    else
                    {
                        Console.WriteLine("[-] Cloud trash skipped (file may be shared/read-only). Removing from local tracking.");
                    }

                    // In all cases, clean up local mapping so it never re-queues
                    string dummy;
                    _fileIdMap.TryRemove(task.MapKey, out dummy);
                    DateTime dummyDt;
                    _fileLastSync.TryRemove(task.MapKey, out dummyDt);
                    RemoveFromManifest(task.ExistingFileId, manifestPath);
                    break;
                }
            }
        }
        catch {}
    }

    private static List<string> BuildQueuedItemsList(List<SyncTask> tasks, int currentIndex, int currentItemPercent)
    {
        var list = new List<string>();
        if (tasks == null) return list;
        int start = Math.Max(0, currentIndex - 15);
        int end = Math.Min(tasks.Count, currentIndex + 60);
        for (int i = start; i < end; i++)
        {
            var t = tasks[i];
            string op = GetOpCode(t.Type);
            string status = (i < currentIndex) ? "Synced" : ((i == currentIndex) ? "Syncing" : "Queued");
            int pct = (i < currentIndex) ? 100 : ((i == currentIndex) ? currentItemPercent : 0);
            list.Add(string.Format("{0}|{1}|{2}|{3}|{4}", t.MapKey.Replace("\\", "/"), op, pct, status, t.FileLength));
        }
        return list;
    }

    private static string GetOpCode(SyncActionType type)
    {
        switch (type)
        {
            case SyncActionType.CreateFolder: return "CTC-DIR";
            case SyncActionType.MoveFile: return "CTC-MOVE";
            case SyncActionType.UpdateFile: return "PTC-EDIT";
            case SyncActionType.UploadFile: return "PTC-UP";
            case SyncActionType.TrashFile: return "PTC-DEL";
            default: return "SYS-SYNC";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024 * 1024 * 1024) return string.Format("{0:0.0} GB", bytes / (1024.0 * 1024 * 1024));
        if (bytes >= 1024 * 1024) return string.Format("{0:0.0} MB", bytes / (1024.0 * 1024));
        if (bytes >= 1024) return string.Format("{0:0} KB", bytes / 1024.0);
        return bytes + " B";
    }

    private static void CollectSafeDeletionTasks(List<SyncTask> tasks)
    {
        if (!Directory.Exists(_syncRoot)) return;

        var missingList = new List<KeyValuePair<string, string>>();

        foreach (var kvp in _fileIdMap)
        {
            string mapKey = kvp.Key;
            string fileId = kvp.Value;

            // Only trash files that belong to Goat Drive sync root
            if (mapKey.StartsWith("Desktop/") || mapKey.StartsWith("Desktop\\") ||
                mapKey.StartsWith("Documents/") || mapKey.StartsWith("Documents\\") ||
                mapKey.StartsWith("Pictures/") || mapKey.StartsWith("Pictures\\"))
            {
                // External backup folders are protected from auto-cloud deletion
                continue;
            }

            string localFullPath = Path.Combine(_syncRoot, mapKey.Replace("/", "\\"));

            if (!File.Exists(localFullPath))
            {
                // Verify it wasn't queued for MoveFile
                bool isBeingMoved = false;
                foreach (var t in tasks)
                {
                    if (t.Type == SyncActionType.MoveFile && t.ExistingFileId == fileId)
                    {
                        isBeingMoved = true;
                        break;
                    }
                }

                if (!isBeingMoved)
                {
                    missingList.Add(kvp);
                }
            }
        }

        // SAFETY CIRCUIT BREAKER:
        // If more than 20 files are missing simultaneously, halt auto-trash to protect from accidental mass wipe!
        const int MAX_AUTO_TRASH_LIMIT = 20;
        if (missingList.Count > MAX_AUTO_TRASH_LIMIT)
        {
            Console.WriteLine("\n[SAFETY CIRCUIT BREAKER] " + missingList.Count + " missing files detected.");
            Console.WriteLine("                         Mass deletion safety triggered. Pausing cloud trash sync to protect your files.");
            SyncStateManager.UpdateState(false, "Safety Paused: " + missingList.Count + " files deleted locally", "", 100, 0, 0, "🛡️ Safety: Mass deletion blocked (" + missingList.Count + " items)");
            return;
        }

        foreach (var kvp in missingList)
        {
            tasks.Add(new SyncTask
            {
                Type = SyncActionType.TrashFile,
                Name = Path.GetFileName(kvp.Key),
                MapKey = kvp.Key,
                ExistingFileId = kvp.Value
            });
        }
    }

    private static void RemoveFromManifest(string fileId, string targetManifestPath = null)
    {
        try
        {
            var paths = new List<string>();
            if (!string.IsNullOrEmpty(targetManifestPath) && File.Exists(targetManifestPath))
            {
                paths.Add(targetManifestPath);
            }
            else
            {
                string baseDir = AccountManager.GetAppBaseDir();
                foreach (var acc in AccountManager.LoadAccounts())
                {
                    string m = Path.Combine(baseDir, acc.ManifestFile);
                    if (File.Exists(m) && !paths.Contains(m)) paths.Add(m);
                }
                if (File.Exists(_manifestPath) && !paths.Contains(_manifestPath)) paths.Add(_manifestPath);
            }

            foreach (var manifestPath in paths)
            {
                if (File.Exists(manifestPath))
                {
                    var lines = File.ReadAllLines(manifestPath);
                    var kept = new List<string>();
                    bool removed = false;
                    foreach (var line in lines)
                    {
                        if (line.Contains("\t" + fileId))
                        {
                            removed = true;
                        }
                        else
                        {
                            kept.Add(line);
                        }
                    }
                    if (removed)
                    {
                        File.WriteAllLines(manifestPath, kept.ToArray(), Encoding.UTF8);
                    }
                }
            }
        }
        catch {}
    }

    private static void UpdateManifestPath(string oldRelPath, string newRelPath, long length, string fileId)
    {
        try
        {
            string manifestPath = _manifestPath;
            if (File.Exists(manifestPath))
            {
                var lines = File.ReadAllLines(manifestPath, Encoding.UTF8);
                bool replaced = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("\t" + fileId))
                    {
                        lines[i] = string.Format("FILE\t{0}\t{1}\t{2}", newRelPath.Replace("\\", "/"), length, fileId);
                        replaced = true;
                        break;
                    }
                }
                if (replaced)
                {
                    File.WriteAllLines(manifestPath, lines, Encoding.UTF8);
                }
                else
                {
                    File.AppendAllText(manifestPath, string.Format("FILE\t{0}\t{1}\t{2}\n", newRelPath.Replace("\\", "/"), length, fileId), Encoding.UTF8);
                }
            }
        }
        catch {}
    }

    private static bool IsFileLocked(string filePath)
    {
        try
        {
            using (var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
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
            var client = GetClientForPath(path);
            byte[] fileBytes = client.DownloadFile(fileId);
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
