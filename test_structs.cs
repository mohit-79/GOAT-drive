using System;
using System.Runtime.InteropServices;

public class TestStructs
{
    [StructLayout(LayoutKind.Sequential)]
    public struct CF_CONNECTION_KEY
    {
        public long Internal;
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

    public static void Main()
    {
        Console.WriteLine("CF_CALLBACK_INFO size: " + Marshal.SizeOf(typeof(CF_CALLBACK_INFO)));
        Console.WriteLine("CF_OPERATION_INFO size: " + Marshal.SizeOf(typeof(CF_OPERATION_INFO)));
        Console.WriteLine("CF_OPERATION_PARAMETERS size: " + Marshal.SizeOf(typeof(CF_OPERATION_PARAMETERS)));
    }
}
