using System;
using System.Threading;
using System.Threading.Tasks;
using Nefarius.Drivers.WinUSB;

namespace RB4InstrumentMapper.Core.Parsing;

internal class XboxWinUsbDevice : XboxDevice
{
	private const byte XBOX_INTERFACE_CLASS = byte.MaxValue;

	private const byte XBOX_INTERFACE_SUB_CLASS = 71;

	private const byte XBOX_INTERFACE_PROTOCOL = 208;

	private USBInterface mainInterface;

	private readonly TaskCompletionSource<bool> finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

	private volatile bool readPackets;

	private volatile bool ioError;

	private volatile bool inputsEnabled;

	private volatile bool previousInputsEnabled;

	public USBDevice UsbDevice { get; private set; }

	private XboxWinUsbDevice(USBDevice usb, USBInterface @interface)
		: base(BackendType.Usb, mapGuide: true, @interface.OutPipe.MaximumPacketSize)
	{
		UsbDevice = usb;
		mainInterface = @interface;
	}

	public static XboxWinUsbDevice TryCreate(string devicePath)
	{
		try
		{
			USBDevice singleDeviceByPath = USBDevice.GetSingleDeviceByPath(devicePath);
			USBInterface uSBInterface = FindMainInterface(singleDeviceByPath);
			if (uSBInterface == null)
			{
				singleDeviceByPath.Dispose();
				return null;
			}
			return new XboxWinUsbDevice(singleDeviceByPath, uSBInterface);
		}
		catch (Exception ex)
		{
			Logging.WriteException("Failed to create WinUSB device!", ex);
			return null;
		}
	}

	public void StartReading()
	{
		if (readPackets)
		{
			return;
		}
		ioError = false;
		readPackets = true;
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				ReadThread();
			}
			catch (Exception ex)
			{
				CaptureLifetime.Log("WinUSB reader " + ex.GetType().Name);
			}
			finally
			{
				readPackets = false;
				finished.TrySetResult(result: true);
			}
		});
		thread.IsBackground = true;
		thread.Start();
	}

	internal async Task StopAndRelease()
	{
		readPackets = false;
		try
		{
			mainInterface.InPipe.Abort();
		}
		catch (Exception ex)
		{
			CaptureLifetime.Log("WinUSB abort " + ex.GetType().Name);
		}
		await finished.Task.ConfigureAwait(continueOnCapturedContext: false);
		Dispose();
	}

	public override void EnableInputs(bool enabled)
	{
		inputsEnabled = enabled;
	}

	private void ReadThread()
	{
		Span<byte> readBuffer = stackalloc byte[mainInterface.InPipe.MaximumPacketSize];
		while (readPackets)
		{
			int num = ReadPacket(readBuffer);
			if (!readPackets || num < 0)
			{
				break;
			}
			bool flag = inputsEnabled;
			if (flag != previousInputsEnabled)
			{
				previousInputsEnabled = flag;
				base.EnableInputs(flag);
			}
			Span<byte> span = readBuffer.Slice(0, num);
			XboxResult xboxResult = HandleRawPacket(span);
			if (xboxResult != XboxResult.Success && xboxResult == XboxResult.UnsupportedDevice)
			{
				SendMessage(XboxConfiguration.PowerOffDevice);
				readPackets = false;
			}
		}
		readPackets = false;
	}

	private int ReadPacket(Span<byte> readBuffer)
	{
		if (ioError)
		{
			return -1;
		}
		int num = 0;
		do
		{
			try
			{
				if (!readPackets)
				{
					return -1;
				}
				return mainInterface.InPipe.Read(readBuffer);
			}
			catch (Exception ex)
			{
				Logging.WriteExceptionVerbose($"Error while reading packet! (Attempt {num + 1})", ex);
			}
		}
		while (++num < 3);
		ioError = true;
		return -1;
	}

	protected override XboxResult SendPacket(Span<byte> data)
	{
		if (ioError)
		{
			return XboxResult.Disconnected;
		}
		int num = 0;
		do
		{
			try
			{
				mainInterface.OutPipe.Write(data);
				return XboxResult.Success;
			}
			catch (Exception ex)
			{
				Logging.WriteExceptionVerbose($"Error while sending packet! (Attempt {num + 1})", ex);
			}
		}
		while (++num < 3);
		ioError = true;
		return XboxResult.Disconnected;
	}

	private static USBInterface FindMainInterface(USBDevice device)
	{
		foreach (USBInterface @interface in device.Interfaces)
		{
			if (@interface.ClassValue != byte.MaxValue || @interface.SubClass != 71 || @interface.Protocol != 208)
			{
				continue;
			}
			USBPipe inPipe = @interface.InPipe;
			if (inPipe != null && inPipe.TransferType == USBTransferType.Interrupt)
			{
				USBPipe outPipe = @interface.OutPipe;
				if (outPipe != null && outPipe.TransferType == USBTransferType.Interrupt)
				{
					return @interface;
				}
			}
		}
		return null;
	}

	protected override void ReleaseManagedResources()
	{
		base.ReleaseManagedResources();
		UsbDevice?.Dispose();
		UsbDevice = null;
		mainInterface = null;
	}
}
