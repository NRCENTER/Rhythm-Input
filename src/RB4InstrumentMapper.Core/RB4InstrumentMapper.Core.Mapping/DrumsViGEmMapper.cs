using System;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class DrumsViGEmMapper : ViGEmMapper
{
	private int previousDpadCymbals;

	private int dpadMask;

	private DrumMapping previousMode;

	public DrumsViGEmMapper(IBackendClient client)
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
		HandleReport(device, in value, ref previousDpadCymbals, ref dpadMask, ref previousMode);
		return SubmitReport();
	}

	internal static void HandleReport(IXbox360Controller device, in XboxDrumInput report, ref int previousDpadCymbals, ref int dpadMask, ref DrumMapping previousMode)
	{
		DrumMapping drumMode = BackendSettings.DrumMode;
		if (drumMode != previousMode)
		{
			device.SetSliderValue(Xbox360Slider.LeftTrigger, 0);
			device.SetAxisValue(Xbox360Axis.LeftThumbX, 0);
			device.SetAxisValue(Xbox360Axis.LeftThumbY, 0);
			device.SetAxisValue(Xbox360Axis.RightThumbX, 0);
			device.SetAxisValue(Xbox360Axis.RightThumbY, 0);
			previousDpadCymbals = (dpadMask = 0);
			previousMode = drumMode;
		}
		if (drumMode == DrumMapping.RPCS3)
		{
			DrumsRPCS3Mapper.HandleReport(device, in report, ref previousDpadCymbals, ref dpadMask);
			return;
		}
		XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
		device.SetButtonState(Xbox360Button.Start, (buttons & XboxGamepadButton.Menu) != 0);
		device.SetButtonState(Xbox360Button.Back, (buttons & XboxGamepadButton.Options) != 0);
		if (drumMode == DrumMapping.Hardware)
		{
			MapDpad_HardwareAccurate(device, in report, ref previousDpadCymbals, ref dpadMask);
			MapDrums_HardwareAccurate(device, in report);
			return;
		}
		device.SetButtonState(Xbox360Button.Up, (buttons & XboxGamepadButton.DpadUp) != 0);
		device.SetButtonState(Xbox360Button.Down, (buttons & XboxGamepadButton.DpadDown) != 0);
		device.SetButtonState(Xbox360Button.Left, (buttons & XboxGamepadButton.DpadLeft) != 0);
		device.SetButtonState(Xbox360Button.Right, (buttons & XboxGamepadButton.DpadRight) != 0);
		MapDrums_Individual(device, in report);
	}

	internal static void MapDpad_HardwareAccurate(IXbox360Controller device, in XboxDrumInput report, ref int previousDpadCymbals, ref int dpadMask)
	{
		int num = ((report.YellowCymbal != 0) ? 1 : 0) | ((report.BlueCymbal != 0) ? 2 : 0);
		if (num != previousDpadCymbals)
		{
			if (num == 0)
			{
				dpadMask = 0;
			}
			if (dpadMask != 0)
			{
				if ((num & 1) == 0)
				{
					dpadMask &= -2;
				}
				else if ((num & 2) == 0)
				{
					dpadMask &= -3;
				}
			}
			if (dpadMask == 0)
			{
				if ((num & 1) != 0)
				{
					dpadMask |= 1;
				}
				else if ((num & 2) != 0)
				{
					dpadMask |= 2;
				}
			}
			previousDpadCymbals = num;
		}
		XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
		device.SetButtonState(Xbox360Button.Up, (dpadMask & 1) != 0 || (buttons & XboxGamepadButton.DpadUp) != 0);
		device.SetButtonState(Xbox360Button.Down, (dpadMask & 2) != 0 || (buttons & XboxGamepadButton.DpadDown) != 0);
		device.SetButtonState(Xbox360Button.Left, (buttons & XboxGamepadButton.DpadLeft) != 0);
		device.SetButtonState(Xbox360Button.Right, (buttons & XboxGamepadButton.DpadRight) != 0);
	}

	internal static void MapDrums_HardwareAccurate(IXbox360Controller device, in XboxDrumInput report)
	{
		byte redPad = report.RedPad;
		byte yellowPad = report.YellowPad;
		byte bluePad = report.BluePad;
		byte greenPad = report.GreenPad;
		bool flag = (redPad | yellowPad | bluePad | greenPad) != 0;
		byte yellowCymbal = report.YellowCymbal;
		byte blueCymbal = report.BlueCymbal;
		byte greenCymbal = report.GreenCymbal;
		bool flag2 = (yellowCymbal | blueCymbal | greenCymbal) != 0;
		XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
		device.SetButtonState(Xbox360Button.B, redPad != 0 || (buttons & XboxGamepadButton.B) != 0);
		device.SetButtonState(Xbox360Button.Y, (yellowPad | yellowCymbal) != 0 || (buttons & XboxGamepadButton.Y) != 0);
		device.SetButtonState(Xbox360Button.X, (bluePad | blueCymbal) != 0 || (buttons & XboxGamepadButton.X) != 0);
		device.SetButtonState(Xbox360Button.A, (greenPad | greenCymbal) != 0 || (buttons & XboxGamepadButton.A) != 0);
		device.SetButtonState(Xbox360Button.RightThumb, flag);
		device.SetButtonState(Xbox360Button.RightShoulder, flag2);
		device.SetButtonState(Xbox360Button.LeftShoulder, (report.Buttons & 0x1000) != 0);
		device.SetButtonState(Xbox360Button.LeftThumb, (report.Buttons & 0x2000) != 0);
		byte value;
		byte value2;
		byte value3;
		byte value4;
		if (flag && flag2)
		{
			value = Math.Max(Math.Max(Math.Max(redPad, yellowCymbal), blueCymbal), greenCymbal);
			value2 = yellowPad;
			value3 = bluePad;
			value4 = greenPad;
		}
		else
		{
			value = redPad;
			value2 = Math.Max(yellowPad, yellowCymbal);
			value3 = Math.Max(bluePad, blueCymbal);
			value4 = Math.Max(greenPad, greenCymbal);
		}
		device.SetAxisValue(Xbox360Axis.LeftThumbX, ByteToVelocity(value));
		device.SetAxisValue(Xbox360Axis.LeftThumbY, ByteToVelocityNegative(value2));
		device.SetAxisValue(Xbox360Axis.RightThumbX, ByteToVelocity(value3));
		device.SetAxisValue(Xbox360Axis.RightThumbY, ByteToVelocityNegative(value4));
	}

	internal static void MapDrums_Individual(IXbox360Controller device, in XboxDrumInput report)
	{
		byte redPad = report.RedPad;
		byte yellowPad = report.YellowPad;
		byte bluePad = report.BluePad;
		byte greenPad = report.GreenPad;
		bool num = (redPad | yellowPad | bluePad | greenPad) != 0;
		byte yellowCymbal = report.YellowCymbal;
		byte blueCymbal = report.BlueCymbal;
		byte greenCymbal = report.GreenCymbal;
		bool flag = (yellowCymbal | blueCymbal | greenCymbal) != 0;
		if (!num && !flag)
		{
			XboxGamepadButton buttons = (XboxGamepadButton)report.Buttons;
			device.SetButtonState(Xbox360Button.A, (buttons & XboxGamepadButton.A) != 0);
			device.SetButtonState(Xbox360Button.B, (buttons & XboxGamepadButton.B) != 0);
			device.SetButtonState(Xbox360Button.X, (buttons & XboxGamepadButton.X) != 0);
			device.SetButtonState(Xbox360Button.Y, (buttons & XboxGamepadButton.Y) != 0);
		}
		else
		{
			device.SetButtonState(Xbox360Button.B, redPad != 0);
			device.SetButtonState(Xbox360Button.Y, yellowPad != 0);
			device.SetButtonState(Xbox360Button.X, bluePad != 0);
			device.SetButtonState(Xbox360Button.A, greenPad != 0);
		}
		device.SetButtonState(Xbox360Button.LeftThumb, yellowCymbal != 0);
		device.SetButtonState(Xbox360Button.RightThumb, blueCymbal != 0);
		device.SetButtonState(Xbox360Button.RightShoulder, greenCymbal != 0);
		device.SetButtonState(Xbox360Button.LeftShoulder, (report.Buttons & 0x1000) != 0);
		device.SetSliderValue(Xbox360Slider.LeftTrigger, (byte)(((report.Buttons & 0x2000) != 0) ? byte.MaxValue : 0));
	}

	private static short ByteToVelocity(byte value)
	{
		value *= 17;
		return (short)(~value.ScaleToUInt16() >> 1);
	}

	private static short ByteToVelocityNegative(byte value)
	{
		value *= 17;
		return (short)((~value.ScaleToUInt16() >> 1) | 0x8000);
	}
}
