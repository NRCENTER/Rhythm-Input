using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RB4InstrumentMapper.Core.Mapping;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxClient : IDisposable, IBackendClient
{
	private DeviceMapper deviceMapper;

	private int descriptorFailCount;

	private readonly Dictionary<byte, byte> previousReceiveSequence = new Dictionary<byte, byte>();

	private readonly Dictionary<byte, byte> previousSendSequence = new Dictionary<byte, byte>();

	private readonly Dictionary<byte, XboxChunkBuffer> chunkBuffers = new Dictionary<byte, XboxChunkBuffer> { 
	{
		4,
		new XboxChunkBuffer()
	} };

	public XboxDevice Parent { get; }

	public XboxArrival Arrival { get; private set; }

	public XboxDescriptor Descriptor { get; private set; }

	public byte ClientId { get; }

	ushort IBackendClient.VendorId => Arrival.VendorId;

	ushort IBackendClient.ProductId => Arrival.ProductId;

	bool IBackendClient.MapGuideButton => Parent.MapGuideButton;

	public XboxClient(XboxDevice parent, byte clientId)
	{
		Parent = parent;
		ClientId = clientId;
	}

	~XboxClient()
	{
		Dispose(disposing: false);
	}

	internal XboxResult HandleMessage(XboxCommandHeader header, ReadOnlySpan<byte> commandData)
	{
		if (header.DataLength != commandData.Length)
		{
			return XboxResult.InvalidMessage;
		}
		try
		{
			if ((header.Flags & XboxCommandFlags.ChunkPacket) != XboxCommandFlags.None)
			{
				if (!chunkBuffers.TryGetValue(header.CommandId, out var value))
				{
					value = new XboxChunkBuffer();
					chunkBuffers.Add(header.CommandId, value);
				}
				XboxResult xboxResult = value.ProcessChunk(ref header, ref commandData);
				switch (xboxResult)
				{
				case XboxResult.Pending:
					return xboxResult;
				default:
					if (header.CommandId == 4)
					{
						descriptorFailCount++;
						if (descriptorFailCount >= 3)
						{
							return XboxResult.UnsupportedDevice;
						}
						XboxResult xboxResult2 = SendMessage(XboxDescriptor.GetDescriptor);
						if (xboxResult2 != XboxResult.Success)
						{
							return xboxResult2;
						}
					}
					return xboxResult;
				case XboxResult.Success:
					break;
				}
			}
		}
		finally
		{
			if ((header.Flags & XboxCommandFlags.NeedsAcknowledgement) != XboxCommandFlags.None)
			{
				SendAcknowledge(ref header, commandData);
			}
		}
		byte? sequenceCount = header.SequenceCount;
		if (sequenceCount.HasValue)
		{
			byte valueOrDefault = sequenceCount.GetValueOrDefault();
			if (previousReceiveSequence.TryGetValue(header.CommandId, out var value2) && valueOrDefault == value2)
			{
				return XboxResult.Success;
			}
			previousReceiveSequence[header.CommandId] = valueOrDefault;
		}
		if ((header.Flags & XboxCommandFlags.SystemCommand) == 0)
		{
			return HandleMapperCommand(header.CommandId, commandData);
		}
		return HandleSystemCommand(header.CommandId, commandData);
	}

	private XboxResult HandleSystemCommand(byte commandId, ReadOnlySpan<byte> commandData)
	{
		return commandId switch
		{
			2 => HandleArrival(commandData), 
			3 => HandleStatus(commandData), 
			4 => HandleDescriptor(commandData), 
			7 => HandleKeystroke(commandData), 
			_ => XboxResult.Success, 
		};
	}

	private XboxResult HandleMapperCommand(byte commandId, ReadOnlySpan<byte> commandData)
	{
		if (!Parent.InputsEnabled)
		{
			return XboxResult.Success;
		}
		if (deviceMapper == null)
		{
			deviceMapper = MapperFactory.GetFallbackMapper(this);
			if (deviceMapper == null)
			{
				return XboxResult.Success;
			}
			Logging.WriteLine("Warning: This device was not encountered during its initial connection! It will use the fallback mapper instead of one specific to its device interface.");
			Logging.WriteLine("Reconnect it (or hit Start before connecting it) to ensure correct behavior.");
		}
		return deviceMapper.HandleMessage(commandId, commandData);
	}

	private XboxResult HandleArrival(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxArrival>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		Logging.WriteLineVerbose($"New client connected with ID {value.SerialNumber:X12}");
		Arrival = value;
		return SendMessage(XboxDescriptor.GetDescriptor);
	}

	private XboxResult HandleStatus(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxStatus>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		if (!value.Connected)
		{
			return XboxResult.Disconnected;
		}
		return XboxResult.Success;
	}

	private XboxResult HandleDescriptor(ReadOnlySpan<byte> data)
	{
		if (!XboxDescriptor.Parse(data, out var descriptor))
		{
			return XboxResult.InvalidMessage;
		}
		Descriptor = descriptor;
		if (Parent.InputsEnabled)
		{
			deviceMapper?.Dispose();
			deviceMapper = MapperFactory.GetByInterfaceIds(this, Descriptor.InterfaceGuids);
		}
		XboxResult xboxResult = SendMessage<XboxConfiguration>(XboxConfiguration.PowerOnDevice);
		if (xboxResult != XboxResult.Success)
		{
			return xboxResult;
		}
		if (Descriptor.OutputCommands.Contains(10))
		{
			xboxResult = SendMessage<XboxLedControl>(XboxLedControl.EnableLed);
			if (xboxResult != XboxResult.Success)
			{
				return xboxResult;
			}
		}
		if (Descriptor.OutputCommands.Contains(6))
		{
			xboxResult = SendMessage<XboxAuthentication.Success>(XboxAuthentication.SuccessMessage);
			if (xboxResult != XboxResult.Success)
			{
				return xboxResult;
			}
		}
		return XboxResult.Success;
	}

	private unsafe XboxResult HandleKeystroke(ReadOnlySpan<byte> data)
	{
		if (data.Length % sizeof(XboxKeystroke) != 0)
		{
			return XboxResult.InvalidMessage;
		}
		ReadOnlySpan<XboxKeystroke> readOnlySpan = MemoryMarshal.Cast<byte, XboxKeystroke>(data);
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			XboxKeystroke key = readOnlySpan[i];
			deviceMapper?.HandleKeystroke(key);
		}
		return XboxResult.Success;
	}

	public XboxCommandHeader MakeHeader(byte commandId, XboxCommandFlags flags)
	{
		if (!previousSendSequence.TryGetValue(commandId, out var value) || value == byte.MaxValue)
		{
			value = 0;
		}
		byte value2 = ++value;
		previousSendSequence[commandId] = value;
		return new XboxCommandHeader
		{
			CommandId = commandId,
			Flags = flags,
			Client = ClientId,
			SequenceCount = value2
		};
	}

	public XboxResult SendMessage(XboxMessage message)
	{
		XboxCommandHeader header = MakeHeader(message.CommandId, message.Flags);
		return SendMessage(header, Span<byte>.Empty);
	}

	public XboxResult SendMessage<T>(in XboxMessage<T> message) where T : unmanaged
	{
		XboxCommandHeader header = MakeHeader(message.CommandId, message.Flags);
		return SendMessage(header, in message.Data);
	}

	private unsafe XboxResult SendMessage<T>(XboxCommandHeader header, in T data) where T : unmanaged
	{
		Span<byte> data2 = new Span<byte>(Unsafe.AsPointer(ref Unsafe.AsRef(in data)), sizeof(T));
		return SendMessage(header, data2);
	}

	private XboxResult SendMessage(XboxCommandHeader header, Span<byte> data)
	{
		return Parent.SendMessage(header, data);
	}

	private XboxResult SendAcknowledge(ref XboxCommandHeader header, ReadOnlySpan<byte> commandData)
	{
		XboxCommandHeader header2;
		XboxProtocolControl.Acknowledge data;
		if (chunkBuffers.TryGetValue(header.CommandId, out var value))
		{
			(header2, data) = XboxProtocolControl.MakeAck(header, value);
		}
		else
		{
			(header2, data) = XboxProtocolControl.MakeAck(header, commandData);
		}
		header.Client = ClientId;
		header.Flags &= ~XboxCommandFlags.NeedsAcknowledgement;
		return SendMessage(header2, in data);
	}

	public void EnableInputs(bool enabled)
	{
		deviceMapper?.Dispose();
		deviceMapper = null;
		if (enabled && Descriptor != null)
		{
			deviceMapper = MapperFactory.GetByInterfaceIds(this, Descriptor.InterfaceGuids);
		}
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}

	private void Dispose(bool disposing)
	{
		if (disposing)
		{
			deviceMapper?.Dispose();
			deviceMapper = null;
		}
	}

	XboxResult IBackendClient.SendMessage<T>(in XboxMessage<T> message)
	{
		return SendMessage(in message);
	}
}
