using System;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;

namespace RB4InstrumentMapper.Core.Mapping;

public static class ViGEmInstance
{
	private static ViGEmClient client;

	private static bool canCreateDevices;

	public static bool Initialized => client != null;

	public static bool AreDevicesAvailable
	{
		get
		{
			if (Initialized)
			{
				return canCreateDevices;
			}
			return false;
		}
	}

	public static bool TryInitialize()
	{
		if (client != null)
		{
			return true;
		}
		try
		{
			client = new ViGEmClient();
			canCreateDevices = true;
			return true;
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to create ViGEmBus client!", ex);
			client = null;
			canCreateDevices = false;
			return false;
		}
	}

	public static IXbox360Controller CreateDevice()
	{
		if (!Initialized)
		{
			throw new ObjectDisposedException("client", "ViGEmBus client is disposed or not initialized yet!");
		}
		try
		{
			return client.CreateXbox360Controller(7085, 1817);
		}
		catch
		{
			canCreateDevices = false;
			throw;
		}
	}

	public static void Dispose()
	{
		client?.Dispose();
		client = null;
	}
}
