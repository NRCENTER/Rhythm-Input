using System;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class GuitarViGEmMapper : ViGEmMapper
{
	public GuitarViGEmMapper(IBackendClient client)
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
		if (!ParsingUtils.TryRead<XboxGuitarInput>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		HandleReport(device, in value);
		return SubmitReport();
	}

	internal static void HandleReport(IXbox360Controller device, in XboxGuitarInput report)
	{
		if (BackendSettings.GuitarRpcS3)
		{
			device.SetButtonState(Xbox360Button.LeftThumb, pressed: false);
			GuitarRPCS3Mapper.HandleReport(device, in report);
		}
		else
		{
			StandardReport(device, in report);
		}
	}

	internal static void StandardReport(IXbox360Controller device, in XboxGuitarInput report)
	{
		device.SetButtonState(Xbox360Button.RightShoulder, pressed: false);
		XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
		device.SetButtonState(Xbox360Button.Start, (buttons & XboxGamepadButton.Menu) != 0);
		device.SetButtonState(Xbox360Button.Back, (buttons & XboxGamepadButton.Options) != 0);
		device.SetButtonState(Xbox360Button.Up, (buttons & XboxGamepadButton.DpadUp) != 0);
		device.SetButtonState(Xbox360Button.Down, (buttons & XboxGamepadButton.DpadDown) != 0);
		device.SetButtonState(Xbox360Button.Left, (buttons & XboxGamepadButton.DpadLeft) != 0);
		device.SetButtonState(Xbox360Button.Right, (buttons & XboxGamepadButton.DpadRight) != 0);
		device.SetButtonState(Xbox360Button.A, report.Green);
		device.SetButtonState(Xbox360Button.B, report.Red);
		device.SetButtonState(Xbox360Button.Y, report.Yellow);
		device.SetButtonState(Xbox360Button.X, report.Blue);
		device.SetButtonState(Xbox360Button.LeftShoulder, report.Orange);
		device.SetButtonState(Xbox360Button.LeftThumb, report.LowerFretsPressed);
		device.SetAxisValue(Xbox360Axis.RightThumbX, report.WhammyBar.ScaleToInt16());
		device.SetAxisValue(Xbox360Axis.RightThumbY, report.Tilt.ScaleToInt16_Positive());
		device.SetSliderValue(Xbox360Slider.LeftTrigger, CalculatePickupSwitch(report.PickupSwitch));
	}

	internal static byte CalculatePickupSwitch(byte rawValue)
	{
		rawValue >>= 4;
		rawValue++;
		return (byte)(51 * rawValue - 25);
	}
}
