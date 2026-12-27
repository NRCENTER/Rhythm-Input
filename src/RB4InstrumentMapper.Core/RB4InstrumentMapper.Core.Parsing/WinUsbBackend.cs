using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nefarius.Drivers.WinUSB;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace RB4InstrumentMapper.Core.Parsing;

public static class WinUsbBackend
{
	private static readonly Guid WinUsbClassGuid = Guid.Parse("88BAE032-5A81-49F0-BC3D-A4FF138216D6");

	private const string XGIP_COMPATIBLE_ID = "USB\\MS_COMP_XGIP10";

	private static readonly DeviceNotificationListener watcher = new DeviceNotificationListener();

	private static readonly ConcurrentDictionary<string, XboxWinUsbDevice> devices = new ConcurrentDictionary<string, XboxWinUsbDevice>();

	private static volatile bool inputsEnabled = false;

	private static readonly Dictionary<string, Task> stopping = new Dictionary<string, Task>(StringComparer.OrdinalIgnoreCase);

	private static readonly HashSet<string> reconnect = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static readonly object deviceLock = new object();

	private static string paused;

	public static int DeviceCount => devices.Count;

	public static bool Initialized { get; private set; } = false;

	public static event Action DeviceCountChanged;

	public static bool Initialize()
	{
		if (Initialized)
		{
			return true;
		}
		try
		{
			USBDeviceInfo[] array = USBDevice.GetDevices(DeviceInterfaceIds.UsbDevice);
			for (int i = 0; i < array.Length; i++)
			{
				AddDevice(array[i].DevicePath);
			}
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to initialize WinUSB backend!", ex);
			ClearDevices();
			return false;
		}
		WinUsbBackend.DeviceCountChanged?.Invoke();
		watcher.DeviceArrived += DeviceArrived;
		watcher.DeviceRemoved += DeviceRemoved;
		watcher.StartListen(DeviceInterfaceIds.UsbDevice);
		Initialized = true;
		return true;
	}

	public static void Uninitialize()
	{
		if (Initialized)
		{
			watcher.StopListen();
			watcher.DeviceArrived -= DeviceArrived;
			watcher.DeviceRemoved -= DeviceRemoved;
			ClearDevices();
			Initialized = false;
		}
	}

	private static void ClearDevices()
	{
		lock (deviceLock)
		{
			Initialized = false;
			reconnect.Clear();
			foreach (string key in devices.Keys)
			{
				RemoveDevice(key);
			}
		}
	}

	private static void DeviceArrived(DeviceEventArgs args)
	{
		lock (deviceLock)
		{
			if (Initialized)
			{
				AddDevice(args.SymLink);
			}
		}
	}

	private static void DeviceRemoved(DeviceEventArgs args)
	{
		lock (deviceLock)
		{
			RemoveDevice(args.SymLink);
		}
	}

	private static bool Matches(string path, string instance)
	{
		if (instance != null)
		{
			return path.StartsWith("\\\\?\\" + instance.Replace('\\', '#') + "#", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static Task PauseAdapter(string instance)
	{
		lock (deviceLock)
		{
			paused = instance;
			foreach (string key in devices.Keys)
			{
				if (Matches(key, instance))
				{
					RemoveDevice(key);
				}
			}
			return Task.WhenAll(from p in stopping
				where Matches(p.Key, instance)
				select p.Value);
		}
	}

	public static void ResumeAdapter()
	{
		lock (deviceLock)
		{
			string text = paused;
			paused = null;
			if (!Initialized || text == null)
			{
				return;
			}
			USBDeviceInfo[] array = USBDevice.GetDevices(DeviceInterfaceIds.UsbDevice);
			foreach (USBDeviceInfo uSBDeviceInfo in array)
			{
				if (Matches(uSBDeviceInfo.DevicePath, text))
				{
					AddDevice(uSBDeviceInfo.DevicePath);
				}
			}
		}
	}

	private static void AddDevice(string devicePath)
	{
		lock (deviceLock)
		{
			if (!CaptureLifetime.Closing)
			{
				if (stopping.ContainsKey(devicePath))
				{
					reconnect.Add(devicePath);
				}
				else if (!Matches(devicePath, paused) && !devices.ContainsKey(devicePath.ToLowerInvariant()))
				{
					OpenDevice(devicePath);
				}
			}
		}
	}

	internal static bool AllowedDongle(string path)
	{
		if (!path.StartsWith("\\\\?\\usb#vid_1430&pid_079b#", StringComparison.OrdinalIgnoreCase))
		{
			return path.StartsWith("\\\\?\\usb#vid_0738&pid_4164#", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static void OpenDevice(string devicePath)
	{
		if (!AllowedDongle(devicePath) || !IsCompatibleDevice(devicePath))
		{
			return;
		}
		devicePath = devicePath.ToLowerInvariant();
		XboxWinUsbDevice xboxWinUsbDevice = XboxWinUsbDevice.TryCreate(devicePath);
		if (xboxWinUsbDevice == null)
		{
			return;
		}
		if (!CaptureLifetime.Enter(devicePath))
		{
			xboxWinUsbDevice.Dispose();
			return;
		}
		try
		{
			xboxWinUsbDevice.EnableInputs(inputsEnabled);
			xboxWinUsbDevice.StartReading();
		}
		catch
		{
			CaptureLifetime.Leave(devicePath);
			xboxWinUsbDevice.Dispose();
			throw;
		}
		CaptureLifetime.Log("WinUSB interrupt reader started");
		devices[devicePath] = xboxWinUsbDevice;
		Logging.WriteLine("USB device " + devicePath + " connected");
		WinUsbBackend.DeviceCountChanged?.Invoke();
	}

	private static void RemoveDevice(string devicePath)
	{
		devicePath = devicePath.ToLowerInvariant();
		reconnect.Remove(devicePath);
		if (!devices.TryRemove(devicePath, out var device))
		{
			return;
		}
		stopping[devicePath] = Task.Run(async delegate
		{
			try
			{
				await device.StopAndRelease().ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception ex)
			{
				CaptureLifetime.Log("WinUSB teardown " + ex.GetType().Name);
				throw;
			}
			finally
			{
				CaptureLifetime.Leave(devicePath);
				lock (deviceLock)
				{
					stopping.Remove(devicePath);
					if (reconnect.Remove(devicePath) && Initialized)
					{
						AddDevice(devicePath);
					}
				}
				CaptureLifetime.Log("WinUSB reader stopped");
			}
		});
		WinUsbBackend.DeviceCountChanged?.Invoke();
	}

	public static void StartCapture()
	{
		if (!Initialized)
		{
			return;
		}
		inputsEnabled = true;
		foreach (XboxWinUsbDevice value in devices.Values)
		{
			value.EnableInputs(inputsEnabled);
		}
	}

	public static void StopCapture()
	{
		if (!Initialized)
		{
			return;
		}
		inputsEnabled = false;
		foreach (XboxWinUsbDevice value in devices.Values)
		{
			value.EnableInputs(inputsEnabled);
		}
	}

	public static bool IsCompatibleDevice(string devicePath)
	{
		try
		{
			return IsCompatibleDevice(PnPDevice.GetDeviceByInterfaceId(devicePath));
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to determine device compatibility!", ex);
			return false;
		}
	}

	public static bool IsCompatibleDevice(PnPDevice device)
	{
		try
		{
			if (device.GetProperty<Guid>(DevicePropertyKey.Device_ClassGuid) != WinUsbClassGuid)
			{
				return false;
			}
			if (!IsXGIPDevice(device))
			{
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to determine device compatibility!", ex);
			return false;
		}
	}

	public static bool IsXGIPDevice(PnPDevice device)
	{
		string[] property = device.GetProperty<string[]>(DevicePropertyKey.Device_CompatibleIds);
		for (int i = 0; i < property.Length; i++)
		{
			if (property[i] == "USB\\MS_COMP_XGIP10")
			{
				return true;
			}
		}
		return false;
	}

	public static USBDevice GetUsbDevice(string devicePath)
	{
		if (devices.TryGetValue(devicePath, out var value))
		{
			return value.UsbDevice;
		}
		return USBDevice.GetSingleDeviceByPath(devicePath);
	}
}
