using System;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class RiffmasterViGEmMapper : ViGEmMapper
{
	public RiffmasterViGEmMapper(IBackendClient client)
		: base(client)
	{
	}

	protected override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
	{
		if (command == 32)
		{
			return ParseInput(data);
		}
		return XboxResult.Success;
	}

	private XboxResult ParseInput(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxRiffmasterInput>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		HandleReport(device, in value);
		return SubmitReport();
	}

	internal static void HandleReport(IXbox360Controller device, in XboxRiffmasterInput report)
	{
		if (BackendSettings.GuitarRpcS3)
		{
			device.SetAxisValue(Xbox360Axis.LeftThumbX, 0);
			device.SetAxisValue(Xbox360Axis.LeftThumbY, 0);
			device.SetButtonState(Xbox360Button.LeftThumb, pressed: false);
			GuitarRPCS3Mapper.HandleReport(device, in report.Base);
		}
		else
		{
			GuitarViGEmMapper.StandardReport(device, in report.Base);
			device.SetAxisValue(Xbox360Axis.LeftThumbX, report.JoystickX);
			device.SetAxisValue(Xbox360Axis.LeftThumbY, report.JoystickY);
			device.SetButtonState(Xbox360Button.LeftThumb, report.JoystickClick | report.Base.LowerFretsPressed);
		}
	}
}
