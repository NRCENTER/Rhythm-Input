using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Nefarius.Utilities.DeviceManagement.Extensions;
using Nefarius.Utilities.DeviceManagement.PnP;
using RB4InstrumentMapper.Core.Parsing;

internal sealed class Adapter
{
	internal const string LiveConnection = "Official Xbox One USB dongle";

	internal const string LegacyName = "Mad Catz Wireless Legacy Game Controller Adapter";

	internal string Id;

	internal string Name;

	internal string Inf;

	internal string Service;

	internal Binding State;

	public string ConnectionName
	{
		get
		{
			if (!(Name == "Mad Catz Wireless Legacy Game Controller Adapter"))
			{
				return "Official Xbox One USB dongle";
			}
			return "Mad Catz Wireless Legacy Game Controller Adapter";
		}
	}

	public override string ToString()
	{
		return Name + "   /   " + ((State == Binding.Other) ? "Check driver" : State.ToString()) + "   /   " + Id.Substring(Id.LastIndexOf('\\') + 1);
	}

	internal static string Model(string id)
	{
		string[] array = (id ?? "").ToUpperInvariant().Split('\\');
		if (array.Length != 3 || array[0] != "USB" || string.IsNullOrWhiteSpace(array[2]))
		{
			return null;
		}
		string text = array[1];
		if (!(text == "VID_1430&PID_079B"))
		{
			if (text == "VID_0738&PID_4164")
			{
				return "Mad Catz Wireless Legacy Game Controller Adapter";
			}
			return null;
		}
		return "Guitar Hero Live (Xbox One)";
	}

	internal static Adapter Identify(string id, IEnumerable<string> hardware, bool gip, string service, string inf, bool winClass)
	{
		string text = Model(id);
		if (text == null || !gip || !hardware.Contains(id.Substring(0, id.LastIndexOf('\\')), StringComparer.OrdinalIgnoreCase))
		{
			return null;
		}
		Binding state = Binding.Other;
		if (winClass && string.Equals(service, "WinUSB", StringComparison.OrdinalIgnoreCase))
		{
			state = Binding.WinUSB;
		}
		if (!winClass && (string.Equals(service, "dc1-controller", StringComparison.OrdinalIgnoreCase) || string.Equals(service, "xboxgip", StringComparison.OrdinalIgnoreCase)))
		{
			state = Binding.Xbox;
		}
		return new Adapter
		{
			Id = id,
			Name = text,
			Service = service,
			Inf = inf,
			State = state
		};
	}

	internal static Adapter Inspect(PnPDevice dev)
	{
		if (dev == null || Model(dev.InstanceId) == null)
		{
			return null;
		}
		return Identify(dev.InstanceId, dev.HardwareIds, WinUsbBackend.IsXGIPDevice(dev), dev.GetProperty<string>(DevicePropertyKey.Device_Service), dev.GetProperty<string>(DevicePropertyKey.Device_DriverInfPath), dev.GetProperty<Guid>(DevicePropertyKey.Device_ClassGuid) == new Guid("88BAE032-5A81-49F0-BC3D-A4FF138216D6"));
	}

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_ID_List_SizeW(out uint size, string filter, uint flags);

	[DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
	private static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, uint size, uint flags);

	internal static string[] Present()
	{
		for (int i = 0; i < 3; i++)
		{
			if (CM_Get_Device_ID_List_SizeW(out var size, "USB", 257u) == 0)
			{
				char[] array = new char[size];
				if (CM_Get_Device_ID_ListW("USB", array, size, 257u) == 0)
				{
					return new string(array).Split(new char[1], StringSplitOptions.RemoveEmptyEntries);
				}
			}
		}
		throw new Exception("Windows could not enumerate connected USB devices. Retry the scan.");
	}

	internal static Adapter[] Scan()
	{
		return Scan(Present());
	}

	internal static bool IsWiredGuitar(string id)
	{
		return id.StartsWith("USB\\VID_0E6F&PID_0247\\", StringComparison.OrdinalIgnoreCase);
	}

	internal static bool PsCandidate(string id)
	{
		string[] array = (id ?? "").ToUpperInvariant().Split('\\');
		if (array.Length == 3 && array[0] == "USB" && array[2].Length > 0 && array[1].StartsWith("VID_0E6F&PID_") && array[1].Length == 17 && !array[1].EndsWith("0247"))
		{
			return !array[1].EndsWith("0248");
		}
		return false;
	}

	internal static bool PsService(string id, string name, string service, string[] compatible)
	{
		if (!PsCandidate(id) || string.IsNullOrWhiteSpace(name))
		{
			return false;
		}
		string text = name.Trim().ToUpperInvariant();
		if (text.Contains("XBOX") || text.Contains("DONGLE") || text.Contains("RECEIVER"))
		{
			return false;
		}
		bool num = text.Contains("PLAYSTATION") || text.Contains("PS4") || text.Contains("PS5");
		bool flag = text.Contains("RIFFMASTER");
		if (num && flag && (text.Contains("(WIRED)") || text.EndsWith(" WIRED") || text.Contains("SERVICE MODE")))
		{
			return true;
		}
		if ((service ?? "").StartsWith("xusb", StringComparison.OrdinalIgnoreCase) || (compatible ?? Array.Empty<string>()).Any((string c) => c.StartsWith("USB\\MS_COMP_XUSB", StringComparison.OrdinalIgnoreCase)))
		{
			return text == "PDP EPIC WIRELESS GUITAR CONTROLLER" || flag;
		}
		return false;
	}

	internal static bool IsPlayStationService(string id)
	{
		if (!PsCandidate(id))
		{
			return false;
		}
		try
		{
			PnPDevice deviceByInstanceId = PnPDevice.GetDeviceByInstanceId(id);
			string property = deviceByInstanceId.GetProperty<string>(DevicePropertyKey.Device_BusReportedDeviceDesc);
			string service = null;
			string[] compatible = null;
			try
			{
				service = deviceByInstanceId.GetProperty<string>(DevicePropertyKey.Device_Service);
			}
			catch
			{
			}
			try
			{
				compatible = deviceByInstanceId.GetProperty<string[]>(DevicePropertyKey.Device_CompatibleIds);
			}
			catch
			{
			}
			return PsService(id, property, service, compatible);
		}
		catch
		{
			return false;
		}
	}

	internal static Adapter[] Scan(string[] ids)
	{
		List<Adapter> list = new List<Adapter>();
		foreach (string item in ids.Where((string x) => Model(x) != null))
		{
			try
			{
				Adapter adapter = Inspect(PnPDevice.GetDeviceByInstanceId(item));
				if (adapter != null)
				{
					list.Add(adapter);
				}
			}
			catch
			{
				list.Add(new Adapter
				{
					Id = item,
					Name = Model(item),
					State = Binding.Other,
					Inf = "unavailable"
				});
			}
		}
		return list.OrderBy((Adapter a) => a.Id).ToArray();
	}

	internal static Binding Current(string id)
	{
		try
		{
			return Inspect(PnPDevice.GetDeviceByInstanceId(id))?.State ?? Binding.Other;
		}
		catch
		{
			return Binding.Other;
		}
	}

	internal static bool CanChange(Adapter a, string id, Binding desired)
	{
		if (Model(id) != null && a != null && string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase))
		{
			if (desired != Binding.WinUSB || a.State != Binding.Xbox)
			{
				if (desired == Binding.Xbox)
				{
					return a.State == Binding.WinUSB;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	internal static string Encode(string id)
	{
		return Convert.ToBase64String(Encoding.Unicode.GetBytes(id));
	}

	internal static int Transition(Adapter source, string id, Binding desired, Action detach, Action bind, Action restore, Func<Binding> current, Action wait)
	{
		if (!CanChange(source, id, desired) || current() != source.State)
		{
			return 10;
		}
		bool flag = false;
		try
		{
			detach();
			flag = true;
			if (desired == Binding.WinUSB)
			{
				bind();
			}
			else
			{
				restore();
			}
		}
		catch
		{
			if (flag && current() == Binding.Other)
			{
				try
				{
					restore();
				}
				catch
				{
				}
			}
		}
		for (int i = 0; i < 24; i++)
		{
			wait();
			if (current() == desired)
			{
				return 0;
			}
		}
		return 13;
	}

	internal static int Apply(string action, string encoded)
	{
		try
		{
			Binding binding = ((action == "--bind-winusb") ? Binding.WinUSB : ((action == "--restore-xbox") ? Binding.Xbox : Binding.Other));
			string id = Encoding.Unicode.GetString(Convert.FromBase64String(encoded));
			if (binding == Binding.Other || Model(id) == null || !Present().Contains(id, StringComparer.OrdinalIgnoreCase))
			{
				return 10;
			}
			if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
			{
				return 11;
			}
			using Mutex mutex = new Mutex(initiallyOwned: false, "Local\\Rhythm Input.DriverChange");
			if (!mutex.WaitOne(0))
			{
				return 12;
			}
			try
			{
				UsbPnPDevice usb = PnPDevice.GetDeviceByInstanceId(id).ToUsbPnPDevice();
				if (!CanChange(Inspect(usb), id, binding))
				{
					return 10;
				}
				return Transition(Inspect(usb), id, binding, delegate
				{
					usb.InstallNullDriver(out var rebootRequired);
					if (rebootRequired)
					{
						usb.CyclePort();
					}
				}, delegate
				{
					usb.InstallCustomDriver("winusb.inf", out var rebootRequired);
					if (rebootRequired)
					{
						usb.CyclePort();
					}
				}, delegate
				{
					usb.Uninstall(out var rebootRequired);
					if (rebootRequired)
					{
						usb.CyclePort();
					}
					Devcon.Refresh();
				}, () => Current(id), delegate
				{
					Thread.Sleep(350);
				});
			}
			finally
			{
				mutex.ReleaseMutex();
			}
		}
		catch
		{
			return 13;
		}
	}
}
