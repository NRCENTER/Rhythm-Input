using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;
using RB4InstrumentMapper.Core.Utility;

namespace RB4InstrumentMapper.Core.Mapping;

public sealed class PsWireless : IDisposable
{
	private class Client : IBackendClient
	{
		public ushort VendorId => 3695;

		public ushort ProductId { get; set; }

		public bool MapGuideButton => false;

		public XboxResult SendMessage(XboxMessage m)
		{
			throw new NotSupportedException();
		}

		public XboxResult SendMessage<T>(in XboxMessage<T> m) where T : unmanaged
		{
			throw new NotSupportedException();
		}

		XboxResult IBackendClient.SendMessage<T>(in XboxMessage<T> message)
		{
			return SendMessage(in message);
		}
	}

	internal sealed class Output : RiffmasterViGEmMapper
	{
		public Output(ushort pid)
			: base(new Client
			{
				ProductId = pid
			})
		{
		}

		protected override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
		{
			if (data.Length >= 15)
			{
				device.SetButtonState(Xbox360Button.Guide, (data[14] & 1) != 0);
			}
			return base.OnMessageReceived(command, data);
		}
	}

	public const ushort PS4 = 586;

	public const ushort PS5 = 585;

	public const string Profile = "PS RiffMaster";

	private static readonly byte[] hat = new byte[8] { 1, 9, 8, 10, 2, 6, 4, 5 };

	private readonly ManualResetEvent stop;

	private readonly object gate = new object();

	private bool finished;

	public volatile string Error;

	public volatile int InstrumentId;

	public bool Exclusive { get; }

	public static ushort Model(string path)
	{
		string[] array = path.ToUpperInvariant().Split('#');
		if (array.Length != 4 || array[0] != "\\\\?\\HID")
		{
			return 0;
		}
		string[] array2 = array[1].Split('&');
		if (array2.Length < 2 || array2[0] != "VID_0E6F" || array2.Any((string s) => s.StartsWith("IG_")))
		{
			return 0;
		}
		if (!(array2[1] == "PID_024A"))
		{
			if (!(array2[1] == "PID_0249"))
			{
				return 0;
			}
			return 585;
		}
		return 586;
	}

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_Interface_List_SizeW(out uint len, ref Guid guid, string id, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string id, [Out] char[] data, uint len, uint flags);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr attr, uint creation, uint flags, IntPtr template);

	[DllImport("hid.dll")]
	private static extern byte HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);

	[DllImport("hid.dll")]
	private static extern byte HidD_FreePreparsedData(IntPtr data);

	[DllImport("hid.dll")]
	private static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);

	private static bool IsGamepad(string path, bool reportConflict = false)
	{
		using SafeFileHandle safeFileHandle = CreateFileW(path, 0u, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid && reportConflict)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		if (safeFileHandle.IsInvalid || HidD_GetPreparsedData(safeFileHandle, out var data) == 0)
		{
			return false;
		}
		try
		{
			ushort[] array = new ushort[32];
			return HidP_GetCaps(data, array) == 1114112 && array[1] == 1 && (array[0] == 5 || array[0] == 4) && array[2] == 64;
		}
		finally
		{
			HidD_FreePreparsedData(data);
		}
	}

	public static string[] Find(string[] active = null)
	{
		Guid guid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
		for (int i = 0; i < 3; i++)
		{
			if (CM_Get_Device_Interface_List_SizeW(out var len, ref guid, null, 0u) != 0)
			{
				continue;
			}
			char[] array = new char[len];
			if (CM_Get_Device_Interface_ListW(ref guid, null, array, len, 0u) == 0)
			{
				return (from p in new string(array).Split(new char[1], StringSplitOptions.RemoveEmptyEntries)
					where Model(p) != 0 && ((active != null && active.Contains(p, StringComparer.OrdinalIgnoreCase)) || IsGamepad(p))
					select p).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
			}
		}
		throw new IOException("Unable to list HID receivers.");
	}

	private static short Axis(int x)
	{
		return (short)((x < 128) ? ((x - 128) * 256) : ((x - 128) * 32767 / 127));
	}

	internal static bool Decode(ushort pid, ReadOnlySpan<byte> b, Span<byte> dst)
	{
		if ((pid != 586 && pid != 585) || b.Length != 64 || b[0] != 1 || dst.Length < 15)
		{
			return false;
		}
		dst.Clear();
		int num = ((pid == 586) ? 5 : 8);
		int num2 = ((pid == 586) ? 44 : 41);
		int num3 = b[num] & 0xF;
		int num4 = b[num + 1];
		dst[0] = (byte)(((num4 & 0x20) >> 3) | ((num4 & 0x10) >> 1));
		dst[1] = (byte)(((num3 < 8) ? hat[num3] : 0) | (num4 & 0x40));
		dst[2] = b[num2 + 1];
		dst[3] = b[num2];
		dst[5] = (byte)(b[num2 + 2] & 0x1F);
		dst[6] = (byte)(b[num2 + 3] & 0x1F);
		short num5 = Axis(b[1]);
		short num6 = (short)Math.Min(32767, -Axis(b[2]));
		dst[10] = (byte)num5;
		dst[11] = (byte)(num5 >> 8);
		dst[12] = (byte)num6;
		dst[13] = (byte)(num6 >> 8);
		dst[14] = (byte)(b[num + 2] & 1);
		return true;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private unsafe static extern bool ReadFile(SafeFileHandle f, byte* data, uint size, out uint used, NativeOverlapped* ov);

	[DllImport("kernel32.dll", SetLastError = true)]
	private unsafe static extern bool GetOverlappedResult(SafeFileHandle f, NativeOverlapped* ov, out uint used, bool wait);

	[DllImport("kernel32.dll")]
	private unsafe static extern bool CancelIoEx(SafeFileHandle f, NativeOverlapped* ov);

	internal static SafeFileHandle OpenReader(string path, bool exclusive)
	{
		SafeFileHandle safeFileHandle = CreateFileW(path, 2147483648u, (!exclusive) ? 3u : 0u, IntPtr.Zero, 3u, 1073741824u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid)
		{
			int lastWin32Error = Marshal.GetLastWin32Error();
			safeFileHandle.Dispose();
			throw new Win32Exception(lastWin32Error);
		}
		return safeFileHandle;
	}

	public PsWireless(string path, bool exclusive, Bindings mapping = null)
	{
		PsWireless psWireless = this;
		ushort pid = Model(path);
		if (pid == 0 || !IsGamepad(path, reportConflict: true))
		{
			throw new IOException("Wireless guitar unavailable.");
		}
		if (!CaptureLifetime.Enter(path))
		{
			throw new Win32Exception(32);
		}
		SafeFileHandle file = null;
		Exclusive = exclusive;
		stop = new ManualResetEvent(initialState: false);
		try
		{
			file = OpenReader(path, exclusive);
			Thread thread = new Thread((ThreadStart)delegate
			{
				try
				{
					using (file)
					{
						CaptureLifetime.Log($"PlayStation {pid:X4} HID started, exclusive={exclusive}");
						psWireless.Read(file, pid, mapping);
					}
				}
				catch (Exception ex)
				{
					psWireless.Error = ex.Message;
					CaptureLifetime.Log("HID reader " + ex.GetType().Name);
				}
				finally
				{
					lock (psWireless.gate)
					{
						psWireless.finished = true;
						psWireless.stop.Dispose();
					}
					CaptureLifetime.Leave(path);
					CaptureLifetime.Log("PlayStation HID stopped");
				}
			});
			thread.IsBackground = true;
			thread.Start();
		}
		catch
		{
			file?.Dispose();
			stop.Dispose();
			CaptureLifetime.Leave(path);
			throw;
		}
	}

	private unsafe void Read(SafeFileHandle file, ushort pid, Bindings mapping)
	{
		using ManualResetEvent manualResetEvent = new ManualResetEvent(initialState: false);
		using SleepTimer sleepTimer = new SleepTimer();
		uint num = InstrumentTiming.Target(3695, pid);
		if (num == 0)
		{
			throw new IOException("Unknown PlayStation receiver.");
		}
		string mode = "HID " + num + " Hz";
		CaptureLifetime.Log("PlayStation mapping target " + num + " Hz");
		WaitHandle[] waitHandles = new WaitHandle[2] { stop, manualResetEvent };
		byte* ptr = stackalloc byte[64];
		byte[] array = new byte[15];
		byte[] array2 = new byte[15];
		Output output = null;
		bool flag = false;
		int num2 = 0;
		int num3 = 0;
		try
		{
			while (!stop.WaitOne(0))
			{
				manualResetEvent.Reset();
				NativeOverlapped nativeOverlapped = new NativeOverlapped
				{
					EventHandle = manualResetEvent.SafeWaitHandle.DangerousGetHandle()
				};
				if (!ReadFile(file, ptr, 64u, out var used, &nativeOverlapped))
				{
					if (Marshal.GetLastWin32Error() != 997)
					{
						throw new Win32Exception(Marshal.GetLastWin32Error());
					}
					if (!manualResetEvent.WaitOne(0))
					{
						num3 = 0;
					}
					if (WaitHandle.WaitAny(waitHandles) == 0)
					{
						CancelIoEx(file, &nativeOverlapped);
						GetOverlappedResult(file, &nativeOverlapped, out used, wait: true);
						break;
					}
					if (!GetOverlappedResult(file, &nativeOverlapped, out used, wait: false))
					{
						throw new Win32Exception(Marshal.GetLastWin32Error());
					}
				}
				if (stop.WaitOne(0))
				{
					break;
				}
				if (num3 == 0)
				{
					uint num4 = InstrumentTiming.Target(3695, pid);
					if (num4 != num)
					{
						num = num4;
						mode = "HID " + num + " Hz";
						CaptureLifetime.Log("PlayStation mapping target " + num + " Hz");
					}
					sleepTimer.WaitForPoll(num);
				}
				if (stop.WaitOne(0))
				{
					break;
				}
				num3 = (num3 + 1) % 16;
				if (used != 64 || !Decode(pid, new ReadOnlySpan<byte>(ptr, 64), array))
				{
					if (++num2 > 100)
					{
						throw new IOException("Unexpected PS wireless report.");
					}
					continue;
				}
				num2 = 0;
				if (output == null)
				{
					output = new Output(pid);
					if (mapping != null)
					{
						Instruments.UseProfile(output, mapping);
					}
					InstrumentId = Instruments.IdOf(output);
				}
				Instruments.Sample(output, mode);
				if (!flag || !array.AsSpan().SequenceEqual(array2))
				{
					switch (output.HandleMessage(32, array))
					{
					default:
						throw new IOException("Virtual guitar disconnected.");
					case XboxResult.Success:
						array.CopyTo(array2, 0);
						flag = true;
						break;
					case XboxResult.Pending:
						break;
					}
				}
			}
		}
		finally
		{
			output?.Dispose();
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			if (!finished)
			{
				stop.Set();
			}
		}
	}
}
