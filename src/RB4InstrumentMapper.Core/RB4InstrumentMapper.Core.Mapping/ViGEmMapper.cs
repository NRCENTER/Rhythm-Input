using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal abstract class ViGEmMapper : DeviceMapper
{
	protected IXbox360Controller device;

	protected bool deviceConnected;

	protected byte userIndex;

	public ViGEmMapper(IBackendClient client)
		: base(client)
	{
		device = ViGEmInstance.CreateDevice();
		device.FeedbackReceived += DeviceConnected;
		device.Connect();
		device.AutoSubmitReport = false;
		Instruments.Add(this, client.VendorId, client.ProductId, (this is PsWireless.Output) ? "Wireless HID" : ((client is GameInputBackendDevice) ? "Windows GameInput" : "WinUSB"));
	}

	private void DeviceConnected(object sender, Xbox360FeedbackReceivedEventArgs args)
	{
		deviceConnected = true;
		userIndex = args.LedNumber;
		Logging.WriteLineVerbose($"Created new ViGEmBus device with user index {userIndex}");
		(sender as IXbox360Controller).FeedbackReceived -= DeviceConnected;
	}

	protected override void MapGuideButton(bool pressed)
	{
		device.SetButtonState(Xbox360Button.Guide, pressed);
		device.SubmitReport();
	}

	protected XboxResult SubmitReport()
	{
		if (!deviceConnected)
		{
			return XboxResult.Pending;
		}
		device.SubmitReport();
		return XboxResult.Success;
	}

	public override void ResetReport()
	{
		try
		{
			device.ResetReport();
			device.SubmitReport();
		}
		catch
		{
		}
	}

	protected override void DisposeManagedResources()
	{
		if (device != null)
		{
			ResetReport();
			try
			{
				device.Disconnect();
			}
			catch
			{
			}
		}
		Instruments.Remove(this);
		device = null;
	}
}
