using System;
using System.IO;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;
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

    public const uint CF_OPERATION_TYPE_TRANSFER_DATA = 0;
    public const uint CF_OPERATION_TYPE_TRANSFER_PLACEHOLDERS = 4;

    public const uint CF_CALLBACK_TYPE_FETCH_DATA = 0;
    public const uint CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2;
    public const uint CF_CALLBACK_TYPE_FETCH_PLACEHOLDERS = 3;
    public const uint CF_CALLBACK_TYPE_CANCEL_FETCH_PLACEHOLDERS = 4;
    public const uint CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF;
    public const uint CF_PLACEHOLDER_CREATE_FLAG_MARK_IN_SYNC = 2;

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

    // Exact 64-bit alignment matching Windows cfapi.h (152 bytes)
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

        private static string ExtractJsonValue(string json, string key)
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
                        Console.WriteLine("[+] Google Drive Access Token refreshed!");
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
    }

    private static CF_CALLBACK _fetchDataDelegate;
    private static CF_CALLBACK _cancelFetchDataDelegate;
    private static CF_CALLBACK _fetchPlaceholdersDelegate;
    private static CF_CALLBACK _cancelFetchPlaceholdersDelegate;
    private static CF_CONNECTION_KEY _connKey;
    private static GoogleDriveClient _gdriveClient;

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string syncRoot = Path.Combine(userHome, "Goat Drive");

        Console.WriteLine("============================================================");
        Console.WriteLine("🐐 GOAT DRIVE PHASE 3: LIVE STREAMING ENGINE");
        Console.WriteLine("Sync Root: " + syncRoot);
        Console.WriteLine("============================================================");

        string tokenPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
        _gdriveClient = new GoogleDriveClient(tokenPath);
        _gdriveClient.GetValidToken();

        if (!Directory.Exists(syncRoot))
        {
            Directory.CreateDirectory(syncRoot);
        }

        // Clean unregister to apply current settings
        CfUnregisterSyncRoot(syncRoot);

        // 1. Register Sync Root with ALWAYS_FULL (3) policy and GoatDrive provider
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
            Hydration = new CF_HYDRATION_POLICY { Primary = 0, Modifier = 0 }, // PARTIAL, NONE
            Population = new CF_POPULATION_POLICY { Primary = 3, Modifier = 0 }, // ALWAYS_FULL
            InSync = 256
        };

        int regHr = CfRegisterSyncRoot(syncRoot, ref reg, ref policies, 0);
        Console.WriteLine("[1] CfRegisterSyncRoot: 0x" + regHr.ToString("X"));

        // 2. Connect Sync Root with full callback handlers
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

        int hr = CfConnectSyncRoot(syncRoot, callbacks, IntPtr.Zero, 0, out _connKey);
        if (hr != 0)
        {
            Console.WriteLine("[-] CfConnectSyncRoot failed: 0x" + hr.ToString("X"));
            return;
        }

        Console.WriteLine("[2] CfConnectSyncRoot: ONLINE (ConnectionKey: " + _connKey.Internal + ")");

        // 3. Create placeholders from manifest.tsv
        string manifestPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "manifest.tsv");
        if (File.Exists(manifestPath))
        {
            Console.WriteLine("[3] Processing manifest.tsv...");
            string[] lines = File.ReadAllLines(manifestPath, Encoding.UTF8);
            int dirCount = 0;
            int fileCount = 0;

            // First pass: create all directories
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 4) continue;

                if (parts[0] == "DIR")
                {
                    string dirPath = Path.Combine(syncRoot, parts[1]);
                    if (!Directory.Exists(dirPath))
                    {
                        Directory.CreateDirectory(dirPath);
                    }
                    dirCount++;
                }
            }

            // Second pass: create 0-byte cloud placeholders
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

                    string fullPath = Path.Combine(syncRoot, relPath);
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
            Console.WriteLine("[+] Populated " + dirCount + " directories and " + fileCount + " 0-byte placeholders!");
        }

        Console.WriteLine("\n============================================================");
        Console.WriteLine("🚀 GOAT DRIVE IS LIVE & SERVING REAL GOOGLE DRIVE FILES!");
        Console.WriteLine("• Double-clicking any file downloads it instantly from Google Drive");
        Console.WriteLine("• Authentic documents open cleanly in their native apps");
        Console.WriteLine("• Press Ctrl+C to cleanly disconnect");
        Console.WriteLine("============================================================\n");

        var resetEvent = new ManualResetEvent(false);
        Console.CancelKeyPress += (s, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\n[*] Shutting down GoatDaemon cleanly...");
            CfDisconnectSyncRoot(_connKey);
            resetEvent.Set();
        };

        AppDomain.CurrentDomain.ProcessExit += (s, e) =>
        {
            CfDisconnectSyncRoot(_connKey);
        };

        resetEvent.WaitOne();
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
                        FileAttributes = 0x20 // FILE_ATTRIBUTE_ARCHIVE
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

            if (hr == 0 && placeholderArray[0].Result == 0)
            {
                return true;
            }
            uint uHr = (uint)hr;
            uint uRes = (uint)placeholderArray[0].Result;
            if (uHr == 0x800700B7 || uRes == 0x800700B7)
            {
                return true;
            }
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
            string path = (info.NormalizedPath != IntPtr.Zero) ? Marshal.PtrToStringUni(info.NormalizedPath) : "";
            Console.WriteLine("[*] FetchPlaceholders callback for: " + path);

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
                    CompletionStatus = 0, // STATUS_SUCCESS
                    PlaceholderTotalCount = 0,
                    PlaceholderArray = IntPtr.Zero,
                    PlaceholderCount = 0,
                    EntriesProcessed = 0
                }
            };

            int hr = CfExecute(ref opInfo, ref opParams);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error in OnFetchPlaceholders: " + ex);
        }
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
                    CompletionStatus = 0, // STATUS_SUCCESS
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
        Console.WriteLine("[*] Hydration cancelled by Windows Shell");
    }
}
