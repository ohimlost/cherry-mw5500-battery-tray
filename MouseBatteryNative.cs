using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mw5500
{
    public sealed class BatteryReading
    {
        public bool Ok { get; set; }
        public int Percent { get; set; }
        public bool Charging { get; set; }
        public string Raw { get; set; }
        public string Error { get; set; }
        public DateTime ReceivedUtc { get; set; }
    }

    public static class HidBatteryReader
    {
        private const ushort VendorId = 0x046A;
        private const ushort ProductId = 0x0133;
        private const ushort BatteryUsagePage = 0xFF11;

        private const uint DigcfPresent = 0x00000002;
        private const uint DigcfDeviceInterface = 0x00000010;
        private const uint GenericRead = 0x80000000;
        private const uint FileShareRead = 0x00000001;
        private const uint FileShareWrite = 0x00000002;
        private const uint OpenExisting = 3;
        private const uint FileAttributeNormal = 0x00000080;
        private const uint FileFlagOverlapped = 0x40000000;
        private const int ErrorIoPending = 997;
        private const int ErrorOperationAborted = 995;
        private const int ErrorNoMoreItems = 259;
        private const uint WaitObject0 = 0;
        private const uint WaitTimeout = 258;
        private const int HidpStatusSuccess = 0x00110000;

        public static BatteryReading Query(int timeoutMilliseconds)
        {
            if (timeoutMilliseconds < 500)
                timeoutMilliseconds = 500;

            try
            {
                List<HidEndpoint> endpoints = EnumerateEndpoints();
                List<HidEndpoint> listeners = endpoints.FindAll(delegate(HidEndpoint item)
                {
                    return item.UsagePage == BatteryUsagePage && item.Usage == 1 && item.InputReportLength == 5;
                });
                if (listeners.Count == 0)
                    return Failure("The MW5500 battery HID interface was not found. The receiver may be disconnected.");
                if (listeners.Count != 1)
                    return Failure("Multiple receivers found; battery source is ambiguous.");
                HidEndpoint listener = listeners[0];

                using (SafeFileHandle listenerHandle = Open(listener.Path, GenericRead, FileAttributeNormal | FileFlagOverlapped))
                {
                    if (!HidD_FlushQueue(listenerHandle))
                        return Failure("Unable to discard old HID reports.");
                    System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
                    string lastRaw = null;

                    while (elapsed.ElapsedMilliseconds < timeoutMilliseconds)
                    {
                        int remaining = (int)Math.Max(1, timeoutMilliseconds - elapsed.ElapsedMilliseconds);

                        using (PendingRead pending = new PendingRead(listenerHandle, Math.Max(5, listener.InputReportLength)))
                        {
                            byte[] report = pending.Wait(remaining);
                            if (report != null)
                            {
                                lastRaw = ToHex(report);
                                BatteryReading parsed = Parse(report);
                                if (parsed != null)
                                    return parsed;
                            }
                        }
                    }

                    string suffix = String.IsNullOrEmpty(lastRaw) ? String.Empty : " Last report: " + lastRaw + ".";
                    return Failure("No new MW5500 battery report was received before the timeout." + suffix);
                }
            }
            catch (Exception ex)
            {
                return Failure(ex.Message);
            }
        }

        public static BatteryReading Parse(byte[] report)
        {
            // This entry point accepts only native FF11 input reports, including report ID.
            // Do not interpret feature responses, payload-only buffers or truncated reports.
            if (report == null || report.Length != 5 || report[0] != 0x05 || report[1] != 0x11)
                return null;
            int status = report[2];
            int percent = status & 0x7F;
            if (percent < 0 || percent > 100)
                return null;

            return new BatteryReading
            {
                Ok = true,
                Percent = percent,
                Charging = (status & 0x80) != 0,
                Raw = ToHex(report),
                ReceivedUtc = DateTime.UtcNow,
                Error = null
            };
        }

        private static BatteryReading Failure(string message)
        {
            return new BatteryReading { Ok = false, Percent = -1, Charging = false, Raw = null, Error = message };
        }

        internal static void Listen(System.Threading.ManualResetEvent stop, Action<BatteryReading> publish)
        {
            List<HidEndpoint> endpoints = EnumerateEndpoints();
            List<HidEndpoint> listeners = endpoints.FindAll(delegate(HidEndpoint e) {
                return e.UsagePage == BatteryUsagePage && e.Usage == 1 && e.InputReportLength == 5;
            });
            if (listeners.Count != 1)
                throw new InvalidOperationException(listeners.Count == 0 ? "ReceiverMissing" : "MultipleReceivers");
            using (SafeFileHandle handle = Open(listeners[0].Path, GenericRead, FileAttributeNormal | FileFlagOverlapped))
            {
                // Discard queued reports from before this connection. Never replay them as fresh.
                if (!HidD_FlushQueue(handle))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to flush HID queue");
                publish(Failure("Waiting"));
                while (!stop.WaitOne(0))
                {
                    using (PendingRead pending = new PendingRead(handle, 5))
                    {
                        // Sleep in the kernel until data or cancellation, without periodic wakeups.
                        byte[] report = pending.Wait(System.Threading.Timeout.Infinite,stop);
                        if (report != null)
                        {
                            BatteryReading reading = Parse(report);
                            if (reading != null) publish(reading);
                        }
                    }
                }
            }
        }

        private static string ToHex(byte[] data)
        {
            return BitConverter.ToString(data).Replace('-', ' ');
        }

        private static SafeFileHandle Open(string path, uint access, uint flags)
        {
            SafeFileHandle handle = CreateFile(path, access, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error, "Unable to open MW5500 HID interface");
            }
            return handle;
        }

        private static List<HidEndpoint> EnumerateEndpoints()
        {
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr deviceInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
            if (deviceInfo == new IntPtr(-1))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to enumerate HID devices");

            List<HidEndpoint> endpoints = new List<HidEndpoint>();
            try
            {
                for (uint index = 0; ; index++)
                {
                    SP_DEVICE_INTERFACE_DATA interfaceData = new SP_DEVICE_INTERFACE_DATA();
                    interfaceData.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                    if (!SetupDiEnumDeviceInterfaces(deviceInfo, IntPtr.Zero, ref hidGuid, index, ref interfaceData))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == ErrorNoMoreItems)
                            break;
                        throw new Win32Exception(error, "Unable to enumerate HID interfaces");
                    }

                    uint requiredSize;
                    SetupDiGetDeviceInterfaceDetail(deviceInfo, ref interfaceData, IntPtr.Zero, 0, out requiredSize, IntPtr.Zero);
                    if (requiredSize == 0)
                        continue;

                    IntPtr detailData = Marshal.AllocHGlobal((int)requiredSize);
                    try
                    {
                        Marshal.WriteInt32(detailData, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(deviceInfo, ref interfaceData, detailData, requiredSize, out requiredSize, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringUni(IntPtr.Add(detailData, 4));
                        HidEndpoint endpoint = Inspect(path);
                        if (endpoint != null)
                            endpoints.Add(endpoint);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailData);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(deviceInfo);
            }
            return endpoints;
        }

        private static HidEndpoint Inspect(string path)
        {
            using (SafeFileHandle handle = CreateFile(path, 0, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, FileAttributeNormal, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                    return null;

                HIDD_ATTRIBUTES attributes = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                if (!HidD_GetAttributes(handle, ref attributes) || attributes.VendorID != VendorId || attributes.ProductID != ProductId)
                    return null;

                IntPtr preparsedData;
                if (!HidD_GetPreparsedData(handle, out preparsedData))
                    return null;

                try
                {
                    HIDP_CAPS capabilities = new HIDP_CAPS();
                    int status = HidP_GetCaps(preparsedData, ref capabilities);
                    if (status != HidpStatusSuccess)
                        return null;

                    return new HidEndpoint
                    {
                        Path = path,
                        UsagePage = capabilities.UsagePage,
                        Usage = capabilities.Usage,
                        InputReportLength = capabilities.InputReportByteLength,
                        FeatureReportLength = capabilities.FeatureReportByteLength
                    };
                }
                finally
                {
                    HidD_FreePreparsedData(preparsedData);
                }
            }
        }

        private sealed class HidEndpoint
        {
            public string Path;
            public ushort UsagePage;
            public ushort Usage;
            public int InputReportLength;
            public int FeatureReportLength;
        }

        private sealed class PendingRead : IDisposable
        {
            private readonly SafeFileHandle handle;
            private readonly int bufferLength;
            private IntPtr buffer;
            private IntPtr overlapped;
            private IntPtr eventHandle;
            private bool pending;
            private bool completedSynchronously;
            private int synchronousLength;
            private bool consumed;

            public PendingRead(SafeFileHandle handle, int bufferLength)
            {
                this.handle = handle;
                this.bufferLength = bufferLength;
                try {
                buffer = Marshal.AllocHGlobal(bufferLength);
                for (int i = 0; i < bufferLength; i++)
                    Marshal.WriteByte(buffer, i, 0);

                eventHandle = CreateEvent(IntPtr.Zero, true, false, null);
                if (eventHandle == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to create HID read event");

                OVERLAPPED value = new OVERLAPPED { hEvent = eventHandle };
                overlapped = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OVERLAPPED)));
                Marshal.StructureToPtr(value, overlapped, false);

                int bytesRead;
                bool result = ReadFile(handle, buffer, bufferLength, out bytesRead, overlapped);
                if (result)
                {
                    completedSynchronously = true;
                    synchronousLength = bytesRead;
                }
                else
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ErrorIoPending)
                        throw new Win32Exception(error, "Unable to begin MW5500 HID read");
                    pending = true;
                }
                }
                catch { Dispose(); throw; }
            }

            public byte[] Wait(int timeoutMilliseconds)
            {
                return Wait(timeoutMilliseconds,null);
            }

            public byte[] Wait(int timeoutMilliseconds,System.Threading.ManualResetEvent stop)
            {
                if(consumed)throw new InvalidOperationException("The HID read has already been consumed.");
                if(stop!=null && stop.WaitOne(0))return null;
                int length;
                if (completedSynchronously)
                {
                    length = synchronousLength;
                    completedSynchronously = false;
                }
                else
                {
                    uint result;
                    if(stop==null)result=WaitForSingleObject(eventHandle,unchecked((uint)timeoutMilliseconds));
                    else {
                        // Cancellation comes first, so an already-stopped reader cannot publish queued data.
                        result=WaitForMultipleObjects(2,new IntPtr[]{stop.SafeWaitHandle.DangerousGetHandle(),eventHandle},false,unchecked((uint)timeoutMilliseconds));
                        if(result==WaitObject0)return null;
                        if(result==WaitObject0+1)result=WaitObject0;
                    }
                    if (result == WaitTimeout)
                        return null;
                    if (result != WaitObject0)
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to wait for MW5500 HID report");
                    if (!GetOverlappedResult(handle, overlapped, out length, false))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to finish MW5500 HID read");
                    pending = false;
                }

                consumed=true;
                if (length <= 0 || length > bufferLength)
                    throw new System.IO.IOException("The HID read completed with an invalid byte count.");
                byte[] resultBytes = new byte[length];
                Marshal.Copy(buffer, resultBytes, 0, length);
                return resultBytes;
            }

            public void Dispose()
            {
                if (pending)
                {
                    CancelIoEx(handle, overlapped);
                    int ignored;
                    if (!GetOverlappedResult(handle, overlapped, out ignored, true))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error != ErrorOperationAborted)
                        {
                            // The handle owns the I/O lifetime; completion has still been observed.
                        }
                    }
                    pending = false;
                }
                if (overlapped != IntPtr.Zero)
                    Marshal.FreeHGlobal(overlapped);
                if (buffer != IntPtr.Zero)
                    Marshal.FreeHGlobal(buffer);
                if (eventHandle != IntPtr.Zero)
                    CloseHandle(eventHandle);
                overlapped = IntPtr.Zero;
                buffer = IntPtr.Zero;
                eventHandle = IntPtr.Zero;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public UIntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            public ushort Reserved0;
            public ushort Reserved1;
            public ushort Reserved2;
            public ushort Reserved3;
            public ushort Reserved4;
            public ushort Reserved5;
            public ushort Reserved6;
            public ushort Reserved7;
            public ushort Reserved8;
            public ushort Reserved9;
            public ushort Reserved10;
            public ushort Reserved11;
            public ushort Reserved12;
            public ushort Reserved13;
            public ushort Reserved14;
            public ushort Reserved15;
            public ushort Reserved16;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid HidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool HidD_FlushQueue(SafeFileHandle handle);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool HidD_GetAttributes(SafeFileHandle HidDeviceObject, ref HIDD_ATTRIBUTES Attributes);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool HidD_GetPreparsedData(SafeFileHandle HidDeviceObject, out IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr PreparsedData, ref HIDP_CAPS Capabilities);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DeviceInterfaceDetailData, uint DeviceInterfaceDetailDataSize, out uint RequiredSize, IntPtr DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ReadFile(SafeFileHandle hFile, IntPtr lpBuffer, int nNumberOfBytesToRead, out int lpNumberOfBytesRead, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetOverlappedResult(SafeFileHandle hFile, IntPtr lpOverlapped, out int lpNumberOfBytesTransferred, [MarshalAs(UnmanagedType.Bool)] bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CancelIoEx(SafeFileHandle hFile, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, [MarshalAs(UnmanagedType.Bool)] bool bManualReset, [MarshalAs(UnmanagedType.Bool)] bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForMultipleObjects(uint count,IntPtr[] handles,[MarshalAs(UnmanagedType.Bool)] bool waitAll,uint timeoutMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);
    }
}
