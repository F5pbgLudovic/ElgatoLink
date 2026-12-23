// ElgatoLink V1.00 - F5PBG 2026 - acces HID minimal (sans bibliotheque externe)
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ElgatoLink
{
    static class Hid
    {
        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;

        [StructLayout(LayoutKind.Sequential)] struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID, ProductID, VersionNumber; }
        [StructLayout(LayoutKind.Sequential)] struct HIDP_CAPS { public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved; public ushort a, b, c, d, e, f, g, h, i, j; }

        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr o);
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("setupapi.dll")] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr w, int flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Auto)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, IntPtr dd);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);

        public class Info { public string Path; public ushort Pid; public int InLen, OutLen, FeatLen; }

        public static List<Info> Find(ushort vid)
        {
            var res = new List<Info>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE
            if (set == (IntPtr)(-1)) return res;
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int req; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringAuto((IntPtr)((long)buf + 4));
                        using (var h = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            var a = new HIDD_ATTRIBUTES(); a.Size = Marshal.SizeOf(a);
                            if (!HidD_GetAttributes(h, ref a) || a.VendorID != vid) continue;
                            IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) continue;
                            HIDP_CAPS caps; HidP_GetCaps(pp, out caps); HidD_FreePreparsedData(pp);
                            if (caps.UsagePage != 0x000C && caps.OutputReportByteLength < 64) continue; // interface des touches (rapports longs)
                            if (caps.OutputReportByteLength < 64) continue;
                            res.Add(new Info { Path = path, Pid = a.ProductID, InLen = caps.InputReportByteLength, OutLen = caps.OutputReportByteLength, FeatLen = caps.FeatureReportByteLength });
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return res;
        }

        public class Dev : IDisposable
        {
            public Info Info; SafeFileHandle hr, hw; FileStream fr, fw;
            public static Dev Open(Info i)
            {
                var d = new Dev { Info = i };
                d.hw = CreateFile(i.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                d.hr = CreateFile(i.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (d.hw.IsInvalid || d.hr.IsInvalid) { d.Dispose(); return null; }
                d.fr = new FileStream(d.hr, FileAccess.Read, 1, false);
                d.fw = new FileStream(d.hw, FileAccess.Write, 1, false);
                return d;
            }
            public int Read(byte[] b) { return fr.Read(b, 0, b.Length); }
            public void Write(byte[] b) { fw.Write(b, 0, b.Length); fw.Flush(); }
            public bool Feature(byte[] b) { return HidD_SetFeature(hw, b, b.Length); }
            public bool GetFeature(byte[] b) { return HidD_GetFeature(hw, b, b.Length); }
            public void Dispose()
            {
                try { if (hr != null && !hr.IsInvalid) CancelIoEx(hr, IntPtr.Zero); } catch { }
                try { if (fr != null) fr.Dispose(); } catch { }
                try { if (fw != null) fw.Dispose(); } catch { }
                if (hr != null) hr.Dispose(); if (hw != null) hw.Dispose();
            }
        }
    }
}
