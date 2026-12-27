using System;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class DrumsRPCS3Mapper : ViGEmMapper
{
	private int previousDpadCymbals;

	private int dpadMask;

	public DrumsRPCS3Mapper(IBackendClient client)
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
		if (!ParsingUtils.TryRead<XboxDrumInput>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		HandleReport(device, in value, ref previousDpadCymbals, ref dpadMask);
		return SubmitReport();
	}

	internal static void HandleReport(IXbox360Controller device, in XboxDrumInput report, ref int previousDpadCymbals, ref int dpadMask)
	{
		XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
		device.SetButtonState(Xbox360Button.Start, (buttons & XboxGamepadButton.Menu) != 0);
		device.SetButtonState(Xbox360Button.Back, (buttons & XboxGamepadButton.Options) != 0);
		DrumsViGEmMapper.MapDpad_HardwareAccurate(device, in report, ref previousDpadCymbals, ref dpadMask);
		byte redPad = report.RedPad;
		byte yellowPad = report.YellowPad;
		byte bluePad = report.BluePad;
		byte greenPad = report.GreenPad;
		byte yellowCymbal = report.YellowCymbal;
		byte blueCymbal = report.BlueCymbal;
		byte greenCymbal = report.GreenCymbal;
		device.SetButtonState(Xbox360Button.B, redPad != 0 || (buttons & XboxGamepadButton.B) != 0);
		device.SetButtonState(Xbox360Button.Y, (yellowPad | yellowCymbal) != 0 || (buttons & XboxGamepadButton.Y) != 0);
		device.SetButtonState(Xbox360Button.X, (bluePad | blueCymbal) != 0 || (buttons & XboxGamepadButton.X) != 0);
		device.SetButtonState(Xbox360Button.A, (greenPad | greenCymbal) != 0 || (buttons & XboxGamepadButton.A) != 0);
		device.SetButtonState(Xbox360Button.LeftThumb, (redPad | yellowPad | bluePad | greenPad) != 0);
		device.SetButtonState(Xbox360Button.RightThumb, (yellowCymbal | blueCymbal | greenCymbal) != 0);
		device.SetButtonState(Xbox360Button.LeftShoulder, (report.Buttons & 0x1000) != 0);
		device.SetButtonState(Xbox360Button.RightShoulder, (report.Buttons & 0x2000) != 0);
	}
}
