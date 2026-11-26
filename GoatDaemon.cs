using System;
using System.IO;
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

    [DllImport("cldapi.dll", ExactSpelling = true)]
    public static extern int CfExecute(
        ref CF_OPERATION_INFO opInfo,
        ref CF_OPERATION_PARAMETERS opParams
    );

    public const uint CF_OPERATION_TYPE_TRANSFER_DATA = 0;
    public const uint CF_OPERATION_TYPE_ACK_DATA = 2;

    public const uint CF_CALLBACK_TYPE_FETCH_DATA = 0;
    public const uint CF_CALLBACK_TYPE_CANCEL_FETCH_DATA = 2;
    public const uint CF_CALLBACK_TYPE_NONE = 0xFFFFFFFF;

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

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CALLBACK_INFO
    {
        public uint StructSize;
        public CF_CONNECTION_KEY ConnectionKey;
        public IntPtr CallbackContext;
        public IntPtr ProcessInfo;
        public IntPtr CommandKey;
        public uint Flags;
        public long FileId;
        public long FileUsn;
        public IntPtr SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public IntPtr FileIdentity;
        public uint FileIdentityLength;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string NormalizedPath;
        public long TransferKey;
        public byte PriorityHint;
        public IntPtr CorrelationVector;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CALLBACK_PARAMETERS_FETCH_DATA
    {
        public uint ParamSize;
        public uint Flags;
        public long RequiredFileOffset;
        public long RequiredLength;
        public long OptionalFileOffset;
        public long OptionalLength;
        public int LastStatus;
        public long RestartResource;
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

    [StructLayout(LayoutKind.Explicit)]
    public struct CF_OPERATION_PARAMETERS
    {
        [FieldOffset(0)]
        public uint ParamSize;

        [FieldOffset(8)]
        public CF_OP_TRANSFER_DATA TransferData;
    }

    private static CF_CALLBACK _fetchDataDelegate;
    private static CF_CALLBACK _cancelFetchDataDelegate;

    public static void Main(string[] args)
    {
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string syncRoot = Path.Combine(userHome, "Goat Drive");

        if (!Directory.Exists(syncRoot))
        {
            Directory.CreateDirectory(syncRoot);
        }

        CfUnregisterSyncRoot(syncRoot);

        var reg = new CF_SYNC_REGISTRATION
        {
            StructSize = (uint)Marshal.SizeOf(typeof(CF_SYNC_REGISTRATION)),
            ProviderName = "GoatDrive.SyncProvider",
            ProviderVersion = "1.0.0",
            ProviderId = new byte[16]
        };

        var policies = new CF_SYNC_POLICIES
        {
            StructSize = (uint)Marshal.SizeOf(typeof(CF_SYNC_POLICIES)),
            Hydration = new CF_HYDRATION_POLICY { Primary = 0, Modifier = 0 }, // PARTIAL, NONE
            Population = new CF_POPULATION_POLICY { Primary = 2, Modifier = 0 }, // ALWAYS_FULL
            InSync = 256
        };

        int regHr = CfRegisterSyncRoot(syncRoot, ref reg, ref policies, 0);
        Console.WriteLine("[*] CfRegisterSyncRoot: 0x" + regHr.ToString("X"));

        _fetchDataDelegate = OnFetchData;
        _cancelFetchDataDelegate = OnCancelFetchData;

        // Only register FETCH_DATA and CANCEL_FETCH_DATA so directory enumeration is never intercepted!
        var callbacks = new CF_CALLBACK_REGISTRATION[]
        {
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_FETCH_DATA, Callback = Marshal.GetFunctionPointerForDelegate(_fetchDataDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_CANCEL_FETCH_DATA, Callback = Marshal.GetFunctionPointerForDelegate(_cancelFetchDataDelegate) },
            new CF_CALLBACK_REGISTRATION { Type = CF_CALLBACK_TYPE_NONE, Callback = IntPtr.Zero }
        };

        CF_CONNECTION_KEY connKey;
        int hr = CfConnectSyncRoot(syncRoot, callbacks, IntPtr.Zero, 0, out connKey);

        if (hr != 0)
        {
            Console.WriteLine("[-] CfConnectSyncRoot failed: 0x" + hr.ToString("X"));
            return;
        }

        Console.WriteLine("[SUCCESS] GoatDaemon is ACTIVE and connected to Windows Cloud Filter!");
        Console.WriteLine("ConnectionKey: " + connKey.Internal);

        var resetEvent = new ManualResetEvent(false);
        AppDomain.CurrentDomain.ProcessExit += (s, e) =>
        {
            CfDisconnectSyncRoot(connKey);
            resetEvent.Set();
        };

        resetEvent.WaitOne();
    }

    private static void OnFetchData(IntPtr callbackInfoPtr, IntPtr callbackParamsPtr)
    {
        try
        {
            var info = (CF_CALLBACK_INFO)Marshal.PtrToStructure(callbackInfoPtr, typeof(CF_CALLBACK_INFO));
            var param = (CF_CALLBACK_PARAMETERS_FETCH_DATA)Marshal.PtrToStructure(callbackParamsPtr, typeof(CF_CALLBACK_PARAMETERS_FETCH_DATA));

            Console.WriteLine("[*] Hydration requested: " + info.NormalizedPath);

            long length = param.RequiredLength;
            IntPtr buffer = Marshal.AllocHGlobal((int)length);
            byte[] zeroBytes = new byte[length];
            Marshal.Copy(zeroBytes, 0, buffer, (int)length);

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
                    Offset = param.RequiredFileOffset,
                    Length = length
                }
            };

            int hr = CfExecute(ref opInfo, ref opParams);
            Console.WriteLine("[*] CfExecute TransferData: 0x" + hr.ToString("X"));
            Marshal.FreeHGlobal(buffer);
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
