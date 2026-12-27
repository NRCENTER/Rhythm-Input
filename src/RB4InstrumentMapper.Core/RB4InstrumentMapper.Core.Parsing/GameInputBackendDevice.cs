using System;
using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using RB4InstrumentMapper.Core.Mapping;
using RB4InstrumentMapper.Core.Utility;
using SharpGameInput;

namespace RB4InstrumentMapper.Core.Parsing;

internal class GameInputBackendDevice : IDisposable, IBackendClient
{
	private const int E_NOTIMPL = -2147467263;

	private IGameInput gameInput;

	private IGameInputDevice device;

	private readonly CaptureWorker worker;

	private readonly string captureKey;

	private volatile bool ioError;

	private byte[] lastReport = Array.Empty<byte>();

	private int lastReportLength;

	private long lastChange;

	public ushort VendorId { get; }

	public ushort ProductId { get; }

	public bool MapGuideButton => false;

	public IGameInputDevice Device => device;

	public GameInputBackendDevice(IGameInput gameInput, IGameInputDevice device)
	{
		worker = new CaptureWorker(ReadThread, Release);
		this.gameInput = gameInput.Duplicate();
		this.device = device.Duplicate();
		ref readonly GameInputDeviceInfo deviceInfo = ref device.DeviceInfo;
		VendorId = deviceInfo.vendorId;
		ProductId = deviceInfo.productId;
		captureKey = "Xbox:" + deviceInfo.deviceId.ToString();
	}

	public void Dispose()
	{
		worker.Dispose();
	}

	public void EnableInputs(bool enabled)
	{
		worker.Enable(enabled);
	}

	private void Release()
	{
		device.Dispose();
		gameInput.Dispose();
	}

	private void ReadThread()
	{
		while (!CaptureLifetime.Enter(captureKey))
		{
			if (CaptureLifetime.Closing || worker.Stop.WaitOne(50))
			{
				return;
			}
		}
		try
		{
			if (!worker.Stop.WaitOne(0))
			{
				ReadSession();
			}
		}
		catch (Exception ex)
		{
			CaptureLifetime.Log("Xbox reader " + ex.GetType().Name);
		}
		finally
		{
			CaptureLifetime.Leave(captureKey);
			long num = Interlocked.Read(ref lastChange);
			string arg = ((num == 0L) ? "no changed reports" : $"{(double)(Stopwatch.GetTimestamp() - num) / (double)Stopwatch.Frequency:F1}s since last changed report");
			CaptureLifetime.Log($"Xbox {VendorId:X4}:{ProductId:X4} reader stopped, {arg}");
		}
	}

	private void ReadSession()
	{
		lastReportLength = 0;
		Interlocked.Exchange(ref lastChange, 0L);
		using DeviceMapper deviceMapper = MapperFactory.GetByHardwareIds(this);
		if (deviceMapper == null)
		{
			GameInputBackend.QueueForRemoval(this);
			return;
		}
		uint num = InstrumentTiming.Target(VendorId, ProductId);
		if (num == 0)
		{
			return;
		}
		string text = $"Timing {num} Hz";
		CaptureLifetime.Log($"Xbox {VendorId:X4}:{ProductId:X4} {text}");
		using SleepTimer sleepTimer = new SleepTimer();
		DeviceMapper deviceMapper2 = deviceMapper;
		LightIGameInputReading prior = default(LightIGameInputReading);
		bool flag = false;
		bool flag2 = true;
		try
		{
			while (!worker.Stop.WaitOne(0))
			{
				uint num2 = InstrumentTiming.Target(VendorId, ProductId);
				if (num2 != num)
				{
					num = num2;
					text = $"Timing {num} Hz";
					CaptureLifetime.Log($"Xbox {VendorId:X4}:{ProductId:X4} {text}");
				}
				sleepTimer.WaitForPoll(num);
				if (worker.Stop.WaitOne(0))
				{
					break;
				}
				LightIGameInputReading reading;
				int currentReading = gameInput.GetCurrentReading(GameInputKind.RawDeviceReport, device, out reading);
				if (currentReading < 0)
				{
					if (currentReading != -2088108029)
					{
						CaptureLifetime.Log($"Xbox read ended 0x{currentReading:X8}");
						if (currentReading != -2088108031)
						{
							Logging.WriteLineVerbose($"Failed to get current reading: 0x{currentReading:X8}");
						}
						break;
					}
					continue;
				}
				bool flag3 = false;
				try
				{
					if (worker.Stop.WaitOne(0))
					{
						break;
					}
					Instruments.Sample(deviceMapper2, text);
					if (flag && flag2 && prior.DangerousGetHandle() != reading.DangerousGetHandle())
					{
						try
						{
							int num3 = CountSkipped(prior, reading);
							Instruments.History(deviceMapper2, num3);
							if (num3 == -2)
							{
								flag2 = false;
							}
						}
						catch (Exception ex)
						{
							flag2 = false;
							Instruments.History(deviceMapper2, -1);
							CaptureLifetime.Log("Reading history unavailable: " + ex.GetType().Name);
						}
					}
					if (!HandleReading(reading, deviceMapper2))
					{
						break;
					}
					if (flag)
					{
						prior.Dispose();
					}
					prior = reading;
					flag = true;
					flag3 = true;
				}
				finally
				{
					if (!flag3)
					{
						reading.Dispose();
					}
				}
			}
		}
		finally
		{
			if (flag)
			{
				prior.Dispose();
			}
		}
	}

	private unsafe int CountSkipped(LightIGameInputReading prior, LightIGameInputReading latest)
	{
		if (lastReportLength == 0 || lastReportLength > 64)
		{
			return -1;
		}
		Span<byte> span = lastReport.AsSpan(0, lastReportLength);
		Span<byte> destination = stackalloc byte[64];
		Span<byte> span2 = stackalloc byte[64];
		span.CopyTo(destination);
		int length = span.Length;
		int num = 0;
		LightIGameInputReading referenceReading = prior;
		bool flag = false;
		try
		{
			for (int i = 0; i < 32; i++)
			{
				LightIGameInputReading reading;
				int nextReading = gameInput.GetNextReading(referenceReading, GameInputKind.RawDeviceReport, device, out reading);
				if (nextReading < 0)
				{
					return (nextReading == -2147467263) ? (-2) : (-1);
				}
				if (flag)
				{
					referenceReading.Dispose();
				}
				referenceReading = reading;
				flag = true;
				bool flag2 = referenceReading.DangerousGetHandle() == latest.DangerousGetHandle();
				if (i == 0 && flag2)
				{
					return 0;
				}
				if (!referenceReading.GetRawReport(out var report))
				{
					return -1;
				}
				using (report)
				{
					int num2 = (int)report.GetRawDataSize();
					if (num2 <= 0 || num2 > 64)
					{
						return -1;
					}
					fixed (byte* buffer = span2)
					{
						if ((int)report.GetRawData((UIntPtr)(ulong)num2, buffer) != num2)
						{
							return -1;
						}
					}
					Span<byte> span3 = span2.Slice(0, num2);
					if (!span3.SequenceEqual(destination.Slice(0, length)))
					{
						num++;
					}
					if (flag2)
					{
						return num - ((!span3.SequenceEqual(span)) ? 1 : 0);
					}
					span3.CopyTo(destination);
					length = num2;
				}
				if (referenceReading.GetTimestamp() > latest.GetTimestamp())
				{
					return -1;
				}
			}
			return -1;
		}
		finally
		{
			if (flag)
			{
				referenceReading.Dispose();
			}
		}
	}

	private unsafe bool HandleReading(LightIGameInputReading reading, DeviceMapper mapper)
	{
		if (!reading.GetRawReport(out var report))
		{
			Logging.WriteLineVerbose("Could not get raw report!");
			return false;
		}
		using (report)
		{
			byte command = (byte)report.ReportInfo.id;
			int num = (int)report.GetRawDataSize();
			byte[] array = null;
			Span<byte> span = ((num <= 64) ? stackalloc byte[64] : ((Span<byte>)(array = ArrayPool<byte>.Shared.Rent(num))));
			Span<byte> span2 = span;
			try
			{
				fixed (byte* buffer = span2)
				{
					int val = (int)report.GetRawData((UIntPtr)(ulong)span2.Length, buffer);
					span2 = span2.Slice(0, Math.Min(val, span2.Length));
				}
				if (span2.IsEmpty)
				{
					return true;
				}
				if (span2.SequenceEqual(lastReport.AsSpan(0, lastReportLength)))
				{
					return true;
				}
				if (lastReport.Length < span2.Length)
				{
					lastReport = new byte[span2.Length];
				}
				span2.CopyTo(lastReport);
				lastReportLength = span2.Length;
				Interlocked.Exchange(ref lastChange, Stopwatch.GetTimestamp());
				PacketLogging.WritePacket(new ReadOnlySpan<byte>(&command, 1), span2, PacketDirection.In);
				if (worker.Stop.WaitOne(0))
				{
					return false;
				}
				if (mapper.HandleMessage(command, span2) == XboxResult.Disconnected)
				{
					return false;
				}
			}
			finally
			{
				if (array != null)
				{
					ArrayPool<byte>.Shared.Return(array);
				}
			}
		}
		return true;
	}

	public XboxResult SendMessage(XboxMessage message)
	{
		return SendMessage(message.CommandId, ReadOnlySpan<byte>.Empty);
	}

	public unsafe XboxResult SendMessage<T>(in XboxMessage<T> message) where T : unmanaged
	{
		return SendMessage(data: new ReadOnlySpan<byte>(Unsafe.AsPointer(ref Unsafe.AsRef(in message.Data)), sizeof(T)), commandId: message.CommandId);
	}

	private unsafe XboxResult SendMessage(byte commandId, ReadOnlySpan<byte> data)
	{
		PacketLogging.WritePacket(new ReadOnlySpan<byte>(&commandId, 1), data, PacketDirection.Out);
		if (ioError)
		{
			return XboxResult.Disconnected;
		}
		int num = 0;
		while (num < 3)
		{
			int num2 = device.CreateRawDeviceReport(commandId, GameInputRawDeviceReportKind.Output, out var report);
			if (num2 < 0)
			{
				if (num2 == -2088108031)
				{
					return XboxResult.Disconnected;
				}
				Logging.WriteLineVerbose($"Failed to create raw report: 0x{num2:X8}");
			}
			else
			{
				using (report)
				{
					if (!data.IsEmpty)
					{
						fixed (byte* buffer = data)
						{
							if (report.SetRawData((UIntPtr)(ulong)data.Length, buffer))
							{
								goto end_IL_0072;
							}
							Logging.WriteLineVerbose("Failed to set raw report data!");
							goto end_IL_005d;
							end_IL_0072:;
						}
					}
					num2 = device.SendRawDeviceOutput(report);
					if (num2 >= 0)
					{
						return XboxResult.Success;
					}
					switch (num2)
					{
					case -2147467263:
						return XboxResult.Success;
					case -2088108031:
						return XboxResult.Disconnected;
					default:
						Logging.WriteLineVerbose($"Failed to send raw report: 0x{num2:X8}");
						break;
					}
					end_IL_005d:;
				}
			}
			num++;
			Logging.WriteLineVerbose($"Error while sending report! (Attempt {num})");
		}
		ioError = true;
		return XboxResult.Disconnected;
	}

	XboxResult IBackendClient.SendMessage<T>(in XboxMessage<T> message)
	{
		return SendMessage(in message);
	}
}
