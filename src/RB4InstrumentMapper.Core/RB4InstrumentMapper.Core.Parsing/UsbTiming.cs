using System;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RB4InstrumentMapper.Core.Parsing;

public static class UsbTiming
{
	private const string CM = "cfgmgr32.dll";

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_ID_List_SizeW(out uint size, string filter, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, uint size, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Locate_DevNodeW(out uint dev, string id, uint flags);

	[DllImport("cfgmgr32.dll")]
	private static extern int CM_Get_Parent(out uint parent, uint dev, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_IDW(uint dev, [Out] char[] id, uint size, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_DevNode_Registry_PropertyW(uint dev, uint prop, out uint type, out uint value, ref uint size, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string id, [Out] char[] list, uint size, uint flags);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr sa, int disposition, int flags, IntPtr template);

	[DllImport("kernel32.dll")]
	private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int cb, [Out] byte[] output, int size, out int used, IntPtr overlapped);

	public static uint Read(ushort vendor, ushort product)
	{
		try
		{
			if (CM_Get_Device_ID_List_SizeW(out var size, "USB", 257u) != 0)
			{
				return 0u;
			}
			char[] array = new char[size];
			if (CM_Get_Device_ID_ListW("USB", array, size, 257u) != 0)
			{
				return 0u;
			}
			string prefix = $"USB\\VID_{vendor:X4}&PID_{product:X4}\\";
			string[] array2 = (from x in new string(array).Split(default(char))
				where x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				select x).ToArray();
			if (array2.Length == 0)
			{
				return 0u;
			}
			uint rate = ReadPort(array2[0], vendor, product);
			return array2.Skip(1).All((string x) => ReadPort(x, vendor, product) == rate) ? rate : 0u;
		}
		catch (Exception ex)
		{
			CaptureLifetime.Log("USB timing " + ex.GetType().Name);
			return 0u;
		}
	}

	private static uint ReadPort(string id, ushort vendor, ushort product)
	{
		uint size = 4u;
		if (CM_Locate_DevNodeW(out var dev, id, 0u) != 0 || CM_Get_Parent(out var parent, dev, 0u) != 0 || CM_Get_DevNode_Registry_PropertyW(dev, 29u, out var type, out var value, ref size, 0u) != 0 || type != 4 || size != 4 || value == 0 || value > 255)
		{
			return 0u;
		}
		char[] array = new char[512];
		char[] array2 = new char[4096];
		Guid guid = new Guid("F18A0E88-C30C-11D0-8815-00A0C906BED8");
		if (CM_Get_Device_IDW(parent, array, 512u, 0u) != 0 || CM_Get_Device_Interface_ListW(ref guid, new string(array).Split(default(char))[0], array2, 4096u, 0u) != 0 || array2[0] == '\0')
		{
			return 0u;
		}
		using SafeFileHandle safeFileHandle = CreateFileW(new string(array2).Split(default(char))[0], 0u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
		byte[] array3 = new byte[1024];
		array3[0] = (byte)value;
		byte[] array4 = new byte[1024];
		if (safeFileHandle.IsInvalid || !DeviceIoControl(safeFileHandle, 2229320u, array3, 1024, array4, 1024, out var used, IntPtr.Zero))
		{
			return 0u;
		}
		return Parse(array4, used, vendor, product);
	}

	internal static uint Parse(byte[] info, int n, ushort vendor, ushort product)
	{
		if (n < 35 || n > info.Length || BitConverter.ToUInt16(info, 12) != vendor || BitConverter.ToUInt16(info, 14) != product || BitConverter.ToUInt32(info, 31) != 1)
		{
			return 0u;
		}
		uint num = BitConverter.ToUInt32(info, 27);
		if (num > (n - 35) / 11)
		{
			return 0u;
		}
		uint num2 = 0u;
		for (int i = 35; i < 35 + 11 * num; i += 11)
		{
			if (info[i] == 7 && info[i + 1] == 5 && (info[i + 2] & 0x80) != 0 && (info[i + 3] & 3) == 3)
			{
				int num3 = info[i + 6];
				if (num3 == 0)
				{
					return 0u;
				}
				uint num4 = info[23] switch
				{
					0 => (num3 < 16) ? 125u : 0u, 
					1 => (num3 == 1) ? 1000u : ((num3 < 4) ? 500u : ((num3 < 8) ? 250u : ((num3 < 16) ? 125u : 0u))), 
					2 => (num3 <= 7) ? (8000u >> num3 - 1) : 0u, 
					_ => 0u, 
				};
				if (num4 == 0 || (num2 != 0 && num4 != num2))
				{
					return 0u;
				}
				num2 = num4;
			}
		}
		return num2;
	}
}
