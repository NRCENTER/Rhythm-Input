using System;
using System.Collections.Generic;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class WirelessLegacyMapper : DeviceMapper
{
	private struct SubMapper
	{
		public XboxWirelessLegacyDeviceType DeviceType;

		public DeviceMapper Mapper;
	}

	private readonly Dictionary<byte, SubMapper> mappers = new Dictionary<byte, SubMapper>();

	public WirelessLegacyMapper(IBackendClient client)
		: base(client)
	{
		client.SendMessage(XboxWirelessLegacyRequestDevices.RequestDevices);
	}

	protected override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
	{
		return command switch
		{
			32 => HandleInput(data), 
			34 => HandleConnection(data), 
			35 => HandleDisconnection(data), 
			_ => XboxResult.Success, 
		};
	}

	private unsafe XboxResult HandleInput(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxWirelessLegacyInputHeader>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		byte userIndex = value.UserIndex;
		if (!mappers.TryGetValue(userIndex, out var value2))
		{
			if (userIndex == 0 && mappers.Count < 1)
			{
				return XboxResult.Pending;
			}
			Logging.WriteLineVerbose($"Missing mapper for wireless legacy user index {userIndex}!");
			return XboxResult.InvalidMessage;
		}
		if (value2.DeviceType != value.DeviceType)
		{
			Logging.WriteLineVerbose($"Wrong input type for wireless legacy user index {userIndex}! Expected {value2.DeviceType}, got {value.DeviceType}");
			return XboxResult.InvalidMessage;
		}
		data = data.Slice(sizeof(XboxWirelessLegacyInputHeader));
		return value2.Mapper?.HandleMessage(32, data) ?? XboxResult.Success;
	}

	private XboxResult HandleConnection(ReadOnlySpan<byte> data)
	{
		if (!XboxWirelessLegacyDeviceConnect.TryParse(data, out var connectInfo))
		{
			return XboxResult.InvalidMessage;
		}
		byte userIndex = connectInfo.UserIndex;
		if (mappers.TryGetValue(userIndex, out var value))
		{
			value.Mapper?.Dispose();
		}
		DeviceMapper mapperForDevice = GetMapperForDevice(in connectInfo);
		if (mapperForDevice != null)
		{
			mappers[userIndex] = new SubMapper
			{
				DeviceType = connectInfo.DeviceType,
				Mapper = mapperForDevice
			};
		}
		return XboxResult.Success;
	}

	private XboxResult HandleDisconnection(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxWirelessLegacyDeviceDisconnect>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		byte userIndex = value.UserIndex;
		if (!mappers.TryGetValue(userIndex, out var value2))
		{
			Logging.WriteLineVerbose($"Missing mapper for legacy adapter user index {userIndex}!");
			return XboxResult.InvalidMessage;
		}
		value2.Mapper?.Dispose();
		mappers.Remove(userIndex);
		return XboxResult.Success;
	}

	public override XboxResult HandleKeystroke(XboxKeystroke key)
	{
		foreach (SubMapper value in mappers.Values)
		{
			XboxResult xboxResult = value.Mapper.HandleKeystroke(key);
			if (xboxResult != XboxResult.Success)
			{
				return xboxResult;
			}
		}
		return XboxResult.Success;
	}

	protected override void MapGuideButton(bool pressed)
	{
	}

	public override void ResetReport()
	{
		foreach (SubMapper value in mappers.Values)
		{
			value.Mapper.ResetReport();
		}
	}

	private DeviceMapper GetMapperForDevice(in XboxWirelessLegacyDeviceConnect connect)
	{
		XboxWirelessLegacyDeviceType deviceType = connect.DeviceType;
		switch (deviceType)
		{
		case XboxWirelessLegacyDeviceType.Guitar:
			return MapperFactory.GetGuitarMapper(client);
		case XboxWirelessLegacyDeviceType.Drums:
			return MapperFactory.GetDrumsMapper(client);
		default:
			Logging.WriteLine($"User index {connect.UserIndex + 1} on the legacy adapter has an unsupported device type {deviceType} (XInput subtype {connect.XInputSubType})!");
			Logging.WriteLine("If you think it should be supported, restart capture with packet logging to a file enabled, go through all of the inputs, and create a GitHub issue with the log file attached.");
			return null;
		}
	}

	protected override void DisposeManagedResources()
	{
		foreach (SubMapper value in mappers.Values)
		{
			value.Mapper.Dispose();
		}
		mappers.Clear();
	}
}
