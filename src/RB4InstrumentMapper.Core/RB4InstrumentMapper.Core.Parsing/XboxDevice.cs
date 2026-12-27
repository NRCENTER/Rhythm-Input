using System;
using System.Collections.Generic;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxDevice : IDisposable
{
	private readonly Dictionary<byte, XboxClient> clients = new Dictionary<byte, XboxClient>();

	private readonly int maxPacketSize;

	private bool inputsEnabled;

	public BackendType Backend { get; }

	public bool MapGuideButton { get; }

	public bool InputsEnabled => inputsEnabled;

	public XboxDevice(BackendType backend)
		: this(backend, mapGuide: false, 0)
	{
	}

	protected XboxDevice(BackendType backend, bool mapGuide, int maxPacket)
	{
		Backend = backend;
		MapGuideButton = mapGuide;
		maxPacketSize = maxPacket;
	}

	~XboxDevice()
	{
		Dispose(disposing: false);
	}

	public XboxResult HandleRawPacket(ReadOnlySpan<byte> data)
	{
		while (!data.IsEmpty)
		{
			if (!XboxCommandHeader.TryParse(data, out var header, out var bytesRead))
			{
				return XboxResult.InvalidMessage;
			}
			int num = bytesRead + header.DataLength;
			if (data.Length < num)
			{
				return XboxResult.InvalidMessage;
			}
			ReadOnlySpan<byte> header2 = data.Slice(0, bytesRead);
			ReadOnlySpan<byte> readOnlySpan = data.Slice(bytesRead, header.DataLength);
			PacketLogging.WritePacket(header2, readOnlySpan, PacketDirection.In);
			XboxResult xboxResult = HandlePacket(header, readOnlySpan);
			if (xboxResult != XboxResult.Success)
			{
				return xboxResult;
			}
			data = data.Slice(num);
		}
		return XboxResult.Success;
	}

	public XboxResult HandlePacket(XboxCommandHeader header, ReadOnlySpan<byte> commandData)
	{
		if (!clients.TryGetValue(header.Client, out var value))
		{
			value = new XboxClient(this, header.Client);
			clients.Add(header.Client, value);
		}
		XboxResult xboxResult = value.HandleMessage(header, commandData);
		switch (xboxResult)
		{
		case XboxResult.UnsupportedDevice:
			value.Dispose();
			clients.Remove(header.Client);
			if (header.Client == 0)
			{
				return xboxResult;
			}
			break;
		case XboxResult.Disconnected:
			value.Dispose();
			clients.Remove(header.Client);
			Logging.WriteLineVerbose($"Client {value.Arrival.SerialNumber:X12} disconnected");
			break;
		default:
			Logging.WriteLineVerbose($"Error handling message: {xboxResult}");
			break;
		case XboxResult.Success:
		case XboxResult.Pending:
			break;
		}
		return XboxResult.Success;
	}

	internal XboxResult SendMessage(XboxMessage message)
	{
		if (clients.TryGetValue(0, out var value))
		{
			return value.SendMessage(message);
		}
		return XboxResult.Disconnected;
	}

	internal XboxResult SendMessage<T>(XboxMessage<T> message) where T : unmanaged
	{
		if (clients.TryGetValue(0, out var value))
		{
			return value.SendMessage(in message);
		}
		return XboxResult.Disconnected;
	}

	internal XboxResult SendMessage(XboxCommandHeader header, Span<byte> data)
	{
		if (maxPacketSize < 4)
		{
			return XboxResult.Success;
		}
		header.DataLength = data.Length;
		header.ChunkIndex = 0;
		int num = header.GetByteLength() + data.Length;
		if (num > maxPacketSize)
		{
			return XboxResult.InvalidMessage;
		}
		Span<byte> span = stackalloc byte[num];
		if (!header.TryWriteToBuffer(span, out var bytesWritten) || !data.TryCopyTo(span.Slice(bytesWritten)))
		{
			return XboxResult.InvalidMessage;
		}
		PacketLogging.WritePacket(span.Slice(0, bytesWritten), data, PacketDirection.Out);
		return SendPacket(span);
	}

	protected virtual XboxResult SendPacket(Span<byte> data)
	{
		return XboxResult.Success;
	}

	public virtual void EnableInputs(bool enabled)
	{
		inputsEnabled = enabled;
		foreach (XboxClient value in clients.Values)
		{
			value?.EnableInputs(enabled);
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
			ReleaseManagedResources();
		}
	}

	protected virtual void ReleaseManagedResources()
	{
		foreach (XboxClient value in clients.Values)
		{
			value.Dispose();
		}
		clients.Clear();
	}
}
