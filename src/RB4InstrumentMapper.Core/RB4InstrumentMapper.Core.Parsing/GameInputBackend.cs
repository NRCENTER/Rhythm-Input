using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using SharpGameInput;

namespace RB4InstrumentMapper.Core.Parsing;

public static class GameInputBackend
{
	private static IGameInput gameInput;

	private static volatile bool inputsEnabled = false;

	private static readonly ConcurrentDictionary<IGameInputDevice, GameInputBackendDevice> devices = new ConcurrentDictionary<IGameInputDevice, GameInputBackendDevice>();

	private static GameInputCallbackToken deviceCallbackToken;

	public static int DeviceCount => devices.Count;

	public static bool Initialized { get; private set; } = false;

	public static event Action DeviceCountChanged;

	public static bool Initialize()
	{
		if (Initialized)
		{
			return true;
		}
		if (!GameInput.Create(out gameInput, out int result))
		{
			Logging.WriteLine($"Failed to create GameInput instance: 0x{result:X8}");
			return false;
		}
		if (!gameInput.RegisterDeviceCallback(null, GameInputKind.RawDeviceReport, GameInputDeviceStatus.Connected, GameInputEnumerationKind.AsyncEnumeration, null, OnDeviceStatusChange, out deviceCallbackToken, out result))
		{
			gameInput?.Dispose();
			Logging.WriteLine($"Failed to register GameInput device callback: 0x{result:X8}");
			return false;
		}
		Initialized = true;
		GameInputBackend.DeviceCountChanged?.Invoke();
		return true;
	}

	public static void Uninitialize()
	{
		if (!Initialized)
		{
			return;
		}
		deviceCallbackToken?.Unregister(1000000uL);
		deviceCallbackToken = null;
		foreach (KeyValuePair<IGameInputDevice, GameInputBackendDevice> device in devices)
		{
			RemoveRegistration(device);
		}
		GameInputBackend.DeviceCountChanged?.Invoke();
		gameInput?.Dispose();
		gameInput = null;
		Initialized = false;
	}

	public static void Refresh()
	{
		if (!Initialized)
		{
			return;
		}
		deviceCallbackToken?.Unregister(1000000uL);
		deviceCallbackToken = null;
		foreach (KeyValuePair<IGameInputDevice, GameInputBackendDevice> device in devices)
		{
			RemoveRegistration(device);
		}
		if (!gameInput.RegisterDeviceCallback(null, GameInputKind.RawDeviceReport, GameInputDeviceStatus.Connected, GameInputEnumerationKind.AsyncEnumeration, null, OnDeviceStatusChange, out deviceCallbackToken, out int result))
		{
			Logging.WriteLine($"Failed to register GameInput device callback: 0x{result:X8}");
		}
		else
		{
			GameInputBackend.DeviceCountChanged?.Invoke();
		}
	}

	public static void StartCapture()
	{
		if (!Initialized)
		{
			return;
		}
		inputsEnabled = true;
		foreach (GameInputBackendDevice value in devices.Values)
		{
			value.EnableInputs(enabled: true);
		}
	}

	public static void StopCapture()
	{
		if (!Initialized)
		{
			return;
		}
		inputsEnabled = false;
		foreach (GameInputBackendDevice value in devices.Values)
		{
			value.EnableInputs(enabled: false);
		}
	}

	private static bool RemoveRegistration(KeyValuePair<IGameInputDevice, GameInputBackendDevice> pair)
	{
		if (!((ICollection<KeyValuePair<IGameInputDevice, GameInputBackendDevice>>)devices).Remove(pair))
		{
			return false;
		}
		pair.Value.Dispose();
		pair.Key.Dispose();
		return true;
	}

	internal static void QueueForRemoval(GameInputBackendDevice device)
	{
		foreach (KeyValuePair<IGameInputDevice, GameInputBackendDevice> device2 in devices)
		{
			if (device2.Value == device)
			{
				if (RemoveRegistration(device2))
				{
					GameInputBackend.DeviceCountChanged?.Invoke();
				}
				break;
			}
		}
	}

	private static void OnDeviceStatusChange(LightGameInputCallbackToken callbackToken, object context, LightIGameInputDevice device, ulong timestamp, GameInputDeviceStatus currentStatus, GameInputDeviceStatus previousStatus)
	{
		if (CaptureLifetime.Closing || (currentStatus & GameInputDeviceStatus.Connected) == (previousStatus & GameInputDeviceStatus.Connected))
		{
			return;
		}
		ref readonly GameInputDeviceInfo deviceInfo = ref device.DeviceInfo;
		if ((deviceInfo.vendorId == 3695 && deviceInfo.productId == 583) || (deviceInfo.deviceFamily != GameInputDeviceFamily.XboxOne && deviceInfo.deviceFamily != GameInputDeviceFamily.Virtual) || (deviceInfo.supportedInput & GameInputKind.RawDeviceReport) == 0)
		{
			return;
		}
		if ((currentStatus & GameInputDeviceStatus.Connected) != GameInputDeviceStatus.NoStatus)
		{
			IGameInputDevice gameInputDevice = device.ToComPtr();
			GameInputBackendDevice gameInputBackendDevice = new GameInputBackendDevice(gameInput, gameInputDevice);
			if (devices.TryAdd(gameInputDevice, gameInputBackendDevice))
			{
				CaptureLifetime.Log($"Xbox {deviceInfo.vendorId:X4}:{deviceInfo.productId:X4} connected");
				gameInputBackendDevice.EnableInputs(inputsEnabled);
				Logging.WriteLine("GameInput device " + DeviceInfoToString(in deviceInfo) + " connected");
				GameInputBackend.DeviceCountChanged?.Invoke();
			}
			else
			{
				gameInputBackendDevice.Dispose();
				gameInputDevice.Dispose();
			}
			return;
		}
		using IGameInputDevice y = device.ToComPtr();
		bool flag = false;
		foreach (KeyValuePair<IGameInputDevice, GameInputBackendDevice> device2 in devices)
		{
			if (EqualityComparer<IGameInputDevice>.Default.Equals(device2.Key, y))
			{
				flag = RemoveRegistration(device2);
				break;
			}
		}
		if (flag)
		{
			CaptureLifetime.Log($"Xbox {deviceInfo.vendorId:X4}:{deviceInfo.productId:X4} disconnected");
			Logging.WriteLine("GameInput device " + DeviceInfoToString(in deviceInfo) + " disconnected");
			GameInputBackend.DeviceCountChanged?.Invoke();
		}
	}

	private unsafe static string DeviceInfoToString(in GameInputDeviceInfo info)
	{
		if (info.displayName != null)
		{
			return $"{info.displayName->ToString()} ({info.deviceId})";
		}
		return $"{info.deviceId}";
	}
}
