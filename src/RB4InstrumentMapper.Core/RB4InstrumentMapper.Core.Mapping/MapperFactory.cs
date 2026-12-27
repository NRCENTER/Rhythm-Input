using System;
using System.Collections.Generic;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal static class MapperFactory
{
	private delegate DeviceMapper CreateMapper(IBackendClient client);

	private static readonly Dictionary<(ushort vendorId, ushort productId), CreateMapper> hardwareIdLookup = new Dictionary<(ushort, ushort), CreateMapper>
	{
		{
			(1848, 16737),
			GetGuitarMapper
		},
		{
			(3695, 368),
			GetGuitarMapper
		},
		{
			(3695, 584),
			GetGuitarMapper
		},
		{
			(1848, 16994),
			GetDrumsMapper
		},
		{
			(3695, 369),
			GetDrumsMapper
		},
		{
			(5168, 1947),
			GetGHLGuitarMapper
		},
		{
			(1848, 16740),
			GetWirelessLegacyMapper
		},
		{
			(1118, 733),
			GetGamepadMapper
		},
		{
			(1118, 2816),
			GetGamepadMapper
		}
	};

	private static readonly Dictionary<Guid, CreateMapper> interfaceGuidLookup = new Dictionary<Guid, CreateMapper>
	{
		{
			XboxDeviceGuids.MadCatzGuitar,
			GetGuitarMapper
		},
		{
			XboxDeviceGuids.PdpGuitar,
			GetGuitarMapper
		},
		{
			XboxDeviceGuids.MadCatzDrumkit,
			GetDrumsMapper
		},
		{
			XboxDeviceGuids.PdpDrumkit,
			GetDrumsMapper
		},
		{
			XboxDeviceGuids.ActivisionGuitarHeroLive,
			GetGHLGuitarMapper
		},
		{
			XboxDeviceGuids.MadCatzLegacyWireless,
			GetWirelessLegacyMapper
		},
		{
			XboxDeviceGuids.XboxGamepad,
			GetGamepadMapper
		}
	};

	private static readonly HashSet<Guid> conflictIgnoredIds = new HashSet<Guid> { XboxDeviceGuids.XboxGamepad };

	private static CreateMapper GetByInterfaceIds(HashSet<Guid> interfaceGuids)
	{
		Guid guid = default(Guid);
		foreach (Guid interfaceGuid in interfaceGuids)
		{
			if (!interfaceGuidLookup.ContainsKey(interfaceGuid))
			{
				continue;
			}
			if (guid != default(Guid))
			{
				if (conflictIgnoredIds.Contains(interfaceGuid))
				{
					continue;
				}
				Logging.WriteLine("More than one recognized interface found! Cannot get specific mapper, device will not be mapped.");
				Logging.WriteLine("Consider filing a GitHub issue with the GUIDs below if this device should be supported:");
				foreach (Guid interfaceGuid2 in interfaceGuids)
				{
					Logging.WriteLine($"- {interfaceGuid2}");
				}
				return null;
			}
			guid = interfaceGuid;
		}
		if (guid == default(Guid))
		{
			Logging.WriteLine("Could not find any supported interface IDs! Device will not be mapped.");
			Logging.WriteLine("Consider filing a GitHub issue with the GUIDs below if this device should be supported:");
			foreach (Guid interfaceGuid3 in interfaceGuids)
			{
				Logging.WriteLine($"- {interfaceGuid3}");
			}
			return null;
		}
		if (!interfaceGuidLookup.TryGetValue(guid, out var value))
		{
			Logging.WriteLine($"Could not get a specific mapper for interface {guid}! Device will not be mapped.");
			Logging.WriteLine("Consider filing a GitHub issue with the GUID above if this device should be supported.");
			return null;
		}
		return value;
	}

	public static DeviceMapper GetByHardwareIds(IBackendClient client)
	{
		if (!hardwareIdLookup.TryGetValue((client.VendorId, client.ProductId), out var value))
		{
			Logging.WriteLineVerbose($"Device with hardware IDs {client.VendorId:X4}:{client.ProductId:X4} is not recognized! Device will not be mapped.");
			return new DummyMapper(client);
		}
		try
		{
			return value(client);
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to create mapper for device!", ex);
			return null;
		}
	}

	public static DeviceMapper GetByInterfaceIds(IBackendClient client, HashSet<Guid> interfaceGuids)
	{
		CreateMapper byInterfaceIds = GetByInterfaceIds(interfaceGuids);
		if (byInterfaceIds == null)
		{
			return new DummyMapper(client);
		}
		try
		{
			return byInterfaceIds(client);
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to create mapper for device!", ex);
			return null;
		}
	}

	private static DeviceMapper GetMapper(IBackendClient client, CreateMapper createViGEm, CreateMapper createRpcs3)
	{
		MappingMode mapperMode = BackendSettings.MapperMode;
		DeviceMapper deviceMapper;
		bool areDevicesAvailable;
		switch (mapperMode)
		{
		case MappingMode.ViGEmBus:
			deviceMapper = (ViGEmInstance.AreDevicesAvailable ? createViGEm(client) : null);
			areDevicesAvailable = ViGEmInstance.AreDevicesAvailable;
			break;
		case MappingMode.RPCS3:
			deviceMapper = (ViGEmInstance.AreDevicesAvailable ? createRpcs3(client) : null);
			areDevicesAvailable = ViGEmInstance.AreDevicesAvailable;
			break;
		default:
			throw new NotImplementedException($"Unhandled mapping mode {mapperMode}!");
		}
		if (deviceMapper != null)
		{
			Logging.WriteLine("Created new " + deviceMapper.GetType().Name);
			if (!areDevicesAvailable)
			{
				Logging.WriteLine("Device limit reached, no new devices will be handled.");
			}
		}
		return deviceMapper;
	}

	public static DeviceMapper GetGamepadMapper(IBackendClient client)
	{
		return null;
	}

	public static DeviceMapper GetGuitarMapper(IBackendClient client)
	{
		CreateMapper createViGEm = ((client.VendorId != 3695 || client.ProductId != 584) ? ((CreateMapper)((IBackendClient c) => new GuitarViGEmMapper(c))) : ((CreateMapper)((IBackendClient c) => new RiffmasterViGEmMapper(c))));
		return GetMapper(client, createViGEm, (IBackendClient c) => new GuitarRPCS3Mapper(c));
	}

	public static DeviceMapper GetDrumsMapper(IBackendClient client)
	{
		return GetMapper(client, (IBackendClient c) => new DrumsViGEmMapper(c), (IBackendClient c) => new DrumsRPCS3Mapper(c));
	}

	public static DeviceMapper GetGHLGuitarMapper(IBackendClient client)
	{
		return GetMapper(client, (IBackendClient c) => new GHLGuitarViGEmMapper(c), (IBackendClient c) => new GHLGuitarViGEmMapper(c));
	}

	public static DeviceMapper GetWirelessLegacyMapper(IBackendClient client)
	{
		WirelessLegacyMapper result = new WirelessLegacyMapper(client);
		Logging.WriteLine("Created new WirelessLegacyMapper mapper");
		return result;
	}

	public static DeviceMapper GetFallbackMapper(IBackendClient client)
	{
		return GetMapper(client, (IBackendClient c) => new FallbackViGEmMapper(c), (IBackendClient c) => new FallbackRPCS3Mapper(c));
	}
}
