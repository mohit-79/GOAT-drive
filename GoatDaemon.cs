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

    [DllImport("cldapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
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

    public class GoogleDriveClient
    {
        private string _clientId;
        private string _clientSecret;
        private string _refreshToken;
        private string _accessToken;
        private DateTime _tokenExpiry = DateTime.MinValue;

        public GoogleDriveClient(string tokenJsonPath)
        {
            if (File.Exists(tokenJsonPath))
            {
                string json = File.ReadAllText(tokenJsonPath);
                _clientId = ExtractJsonValue(json, "client_id");
                _clientSecret = ExtractJsonValue(json, "client_secret");
                _refreshToken = ExtractJsonValue(json, "refresh_token");
                _accessToken = ExtractJsonValue(json, "token");
            }
        }

        public static string ExtractJsonValue(string json, string key)
        {
            var match = Regex.Match(json, "\"" + key + "\":\\s*\"([^\"]+)\"");
            return match.Success ? match.Groups[1].Value : "";
        }

        public string GetValidToken()
        {
            if (DateTime.UtcNow < _tokenExpiry && !string.IsNullOrEmpty(_accessToken))
            {
                return _accessToken;
            }

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
                var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
                req.Method = "POST";
                req.ContentType = "application/x-www-form-urlencoded";

                string body = string.Format("client_id={0}&client_secret={1}&refresh_token={2}&grant_type=refresh_token",
                    Uri.EscapeDataString(_clientId),
                    Uri.EscapeDataString(_clientSecret),
                    Uri.EscapeDataString(_refreshToken));

                byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
                req.ContentLength = bodyBytes.Length;
                using (var stream = req.GetRequestStream())
                {
                    stream.Write(bodyBytes, 0, bodyBytes.Length);
                }

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream()))
                {
                    string resJson = reader.ReadToEnd();
                    string newToken = ExtractJsonValue(resJson, "access_token");
                    if (!string.IsNullOrEmpty(newToken))
                    {
                        _accessToken = newToken;
                        _tokenExpiry = DateTime.UtcNow.AddMinutes(50);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[-] Token refresh failed: " + ex.Message);
            }

            return _accessToken;
        }

        public byte[] DownloadFile(string fileId)
        {
            try
            {
                string token = GetValidToken();
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

                string url = "https://www.googleapis.com/drive/v3/files/" + fileId + "?alt=media";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Headers["Authorization"] = "Bearer " + token;

                try
                {
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var ms = new MemoryStream())
                    {
                        resp.GetResponseStream().CopyTo(ms);
                        return ms.ToArray();
                    }
                }
                catch (WebException wex)
                {
                    var httpResp = wex.Response as HttpWebResponse;
                    if (httpResp != null && (int)httpResp.StatusCode == 403)
                    {
                        // Fallback: Export Google Doc / Sheet as PDF
                        string exportUrl = "https://www.googleapis.com/drive/v3/files/" + fileId + "/export?mimeType=application/pdf";
                        var exportReq = (HttpWebRequest)WebRequest.Create(exportUrl);
                        exportReq.Method = "GET";
                        exportReq.Headers["Authorization"] = "Bearer " + token;

                        using (var resp = (HttpWebResponse)exportReq.GetResponse())
                        using (var ms = new MemoryStream())
                        {
                            resp.GetResponseStream().CopyTo(ms);
                            return ms.ToArray();
                        }
                    }
                    throw;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[-] DownloadFile error for " + fileId + ": " + ex.Message);
                return null;
            }
        }

        public string CreateFolder(string folderName, string parentId)
        {
            try
            {
                string token = GetValidToken();
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

                var req = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/files");
                req.Method = "POST";
                req.ContentType = "application/json; charset=UTF-8";
                req.Headers["Authorization"] = "Bearer " + token;

                string parentPart = (string.IsNullOrEmpty(parentId) || parentId == "root") ? "" : ",\"parents\":[\"" + parentId + "\"]";
                string body = "{\"name\":\"" + folderName + "\",\"mimeType\":\"application/vnd.google-apps.folder\"" + parentPart + "}";
                byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
                req.ContentLength = bodyBytes.Length;
                using (var s = req.GetRequestStream()) { s.Write(bodyBytes, 0, bodyBytes.Length); }

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream()))
                {
                    string res = reader.ReadToEnd();
                    return ExtractJsonValue(res, "id");
                }
            }
            catch (WebException wex)
            {
                var httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && (int)httpResp.StatusCode == 403)
                {
                    // Insufficient permissions for shared parent
                    return "FORBIDDEN_PARENT";
                }
                return "";
            }
            catch
            {
                return "";
            }
        }

        public string UploadFile(string filePath, string parentId)
        {
            try
            {
                string token = GetValidToken();
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
                string fileName = Path.GetFileName(filePath);
                byte[] fileData = File.ReadAllBytes(filePath);

                var initReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable");
                initReq.Method = "POST";
                initReq.Headers["Authorization"] = "Bearer " + token;
                initReq.ContentType = "application/json; charset=UTF-8";

                string parentPart = (string.IsNullOrEmpty(parentId) || parentId == "root") ? "" : ",\"parents\":[\"" + parentId + "\"]";
                string metadata = "{\"name\":\"" + fileName + "\"" + parentPart + "}";
                byte[] metaBytes = Encoding.UTF8.GetBytes(metadata);
                initReq.ContentLength = metaBytes.Length;
                using (var s = initReq.GetRequestStream()) { s.Write(metaBytes, 0, metaBytes.Length); }

                string uploadUri = "";
                using (var resp = (HttpWebResponse)initReq.GetResponse())
                {
                    uploadUri = resp.Headers["Location"];
                }

                var putReq = (HttpWebRequest)WebRequest.Create(uploadUri);
                putReq.Method = "PUT";
                putReq.ContentLength = fileData.Length;
                using (var s = putReq.GetRequestStream())
                {
                    s.Write(fileData, 0, fileData.Length);
                }

                using (var resp = (HttpWebResponse)putReq.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream()))
                {
                    string res = reader.ReadToEnd();
                    return ExtractJsonValue(res, "id");
                }
            }
            catch (WebException wex)
            {
                var httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && (int)httpResp.StatusCode == 403)
                {
                    return "FORBIDDEN_PARENT";
                }
                return "";
            }
            catch
            {
                return "";
            }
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
    private static HashSet<string> _skippedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _syncRoot = Path.Combine(userHome, "Goat Drive");

        Console.WriteLine("============================================================");
        Console.WriteLine("🐐 GOAT DRIVE PHASE 4: NON-BLOCKING UPLOAD & STREAMING ENGINE");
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

        // 3. Ingest existing placeholders from manifest.tsv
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

                    string fullPath = Path.Combine(_syncRoot, relPath);
                    string parentDir = Path.GetDirectoryName(fullPath);
                    string fileName = Path.GetFileName(fullPath);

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
            Console.WriteLine("[+] Loaded " + dirCount + " directories and " + fileCount + " 0-byte placeholders!");
        }

        // 4. Start Background Upload Scanner & Monitor
        var uploadThread = new Thread(UploadScannerLoop)
        {
            IsBackground = true,
            Name = "GoatUploadScanner"
        };
        uploadThread.Start();

        Console.WriteLine("\n============================================================");
        Console.WriteLine("🚀 GOAT DRIVE PHASE 4 IS ACTIVE");
        Console.WriteLine("• Non-blocking copy/paste into Goat Drive");
        Console.WriteLine("• Automatic recursive folder upload to Google Drive");
        Console.WriteLine("• On-demand hydration & streaming live");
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
                ScanDirectoryForUploads(_syncRoot);
            }
            catch {}
            Thread.Sleep(2000);
        }
    }

    private static void ScanDirectoryForUploads(string currentDir)
    {
        if (!Directory.Exists(currentDir)) return;

        // 1. Process directories
        string[] subDirs = Directory.GetDirectories(currentDir);
        foreach (string subDir in subDirs)
        {
            string dirName = Path.GetFileName(subDir);
            if (dirName.StartsWith(".") || dirName.StartsWith("~") || dirName.Contains(".tmp")) continue;

            string relPath = GetRelativePath(_syncRoot, subDir);
            if (!_folderIdMap.ContainsKey(relPath) && !_skippedPaths.Contains(relPath))
            {
                string parentRel = GetRelativePath(_syncRoot, currentDir);
                string parentId = _folderIdMap.ContainsKey(parentRel) ? _folderIdMap[parentRel] : "root";

                Console.WriteLine("\n[UPLOAD] New folder detected: " + relPath);
                Console.WriteLine("         Creating on Google Drive (ParentId: " + parentId + ")...");
                string newFolderId = _gdriveClient.CreateFolder(dirName, parentId);

                if (!string.IsNullOrEmpty(newFolderId) && newFolderId != "FORBIDDEN_PARENT")
                {
                    _folderIdMap[relPath] = newFolderId;
                    Console.WriteLine("[SUCCESS] Folder created on Google Drive! ID: " + newFolderId);
                }
                else
                {
                    _skippedPaths.Add(relPath);
                }
            }

            ScanDirectoryForUploads(subDir);
        }

        // 2. Process files
        string[] files = Directory.GetFiles(currentDir);
        foreach (string filePath in files)
        {
            try
            {
                string fileName = Path.GetFileName(filePath);
                if (fileName.StartsWith(".") || fileName.StartsWith("~$") || fileName.EndsWith(".tmp")) continue;

                string relPath = GetRelativePath(_syncRoot, filePath);
                if (_skippedPaths.Contains(relPath)) continue;

                var fi = new FileInfo(filePath);
                bool isPlaceholder = (fi.Attributes & (FileAttributes)0x400) != 0;

                if (!isPlaceholder && fi.Length > 0)
                {
                    if (IsFileLocked(filePath)) continue;

                    string parentRel = GetRelativePath(_syncRoot, currentDir);
                    string parentId = _folderIdMap.ContainsKey(parentRel) ? _folderIdMap[parentRel] : "root";

                    Console.WriteLine("\n[UPLOAD] New file detected: " + relPath);
                    Console.WriteLine("         Uploading to Google Drive (" + fi.Length + " bytes)...");

                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    string fileId = _gdriveClient.UploadFile(filePath, parentId);
                    sw.Stop();

                    if (!string.IsNullOrEmpty(fileId) && fileId != "FORBIDDEN_PARENT")
                    {
                        Console.WriteLine("         Upload complete in " + sw.ElapsedMilliseconds + " ms! (FileId: " + fileId + ")");
                        ConvertToCloudPlaceholder(filePath, fileId);
                    }
                    else
                    {
                        _skippedPaths.Add(relPath);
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
            var param = (CF_CALLBACK_PARAMETERS)Marshal.PtrToStructure(callbackParamsPtr, typeof(CF_CALLBACK_PARAMETERS));

            string path = (info.NormalizedPath != IntPtr.Zero) ? Marshal.PtrToStringUni(info.NormalizedPath) : "";
            Console.WriteLine("\n[HYDRATION] User requested file: " + path);

            string fileId = "";
            if (info.FileIdentity != IntPtr.Zero && info.FileIdentityLength > 0)
            {
                byte[] idBytes = new byte[info.FileIdentityLength];
                Marshal.Copy(info.FileIdentity, idBytes, 0, (int)info.FileIdentityLength);
                fileId = Encoding.UTF8.GetString(idBytes);
            }

            Console.WriteLine("            Downloading from Google Drive API (FileId: " + fileId + ")...");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] fileBytes = _gdriveClient.DownloadFile(fileId);
            sw.Stop();

            if (fileBytes == null || fileBytes.Length == 0)
            {
                Console.WriteLine("[-] FAILED: Could not download bytes from Google Drive.");
                return;
            }

            Console.WriteLine("            Downloaded " + fileBytes.Length + " bytes in " + sw.ElapsedMilliseconds + " ms!");

            long totalLen = fileBytes.Length;
            IntPtr buffer = Marshal.AllocHGlobal((int)totalLen);
            Marshal.Copy(fileBytes, 0, buffer, (int)totalLen);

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
            Marshal.FreeHGlobal(buffer);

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
