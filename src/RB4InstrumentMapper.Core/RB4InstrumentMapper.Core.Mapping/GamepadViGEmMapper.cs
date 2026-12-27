using System;
using System.Diagnostics;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class GamepadViGEmMapper : ViGEmMapper
{
	private bool rumbling;

	private Stopwatch rumbleCooldown = new Stopwatch();

	public GamepadViGEmMapper(IBackendClient client)
		: base(client)
	{
		rumbleCooldown.Start();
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
		if (!ParsingUtils.TryRead<XboxGamepadInput>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		HandleReport(device, in value);
		float num = Math.Abs((float)value.LeftStickX / 32768f);
		float num2 = Math.Abs((float)value.LeftStickY / 32768f);
		XboxMessage<XboxGamepadRumble> message;
		if (Math.Max(num, num2) > 0.1f)
		{
			if (rumbleCooldown.ElapsedMilliseconds > 50)
			{
				rumbling = true;
				byte left = (byte)(num * 255f);
				byte right = (byte)(num2 * 255f);
				IBackendClient backendClient = client;
				message = XboxGamepadRumble.Create(left, right);
				backendClient.SendMessage(in message);
				rumbleCooldown.Restart();
			}
		}
		else if (rumbling)
		{
			rumbling = false;
			IBackendClient backendClient2 = client;
			message = XboxGamepadRumble.Create(0, 0);
			backendClient2.SendMessage(in message);
		}
		return SubmitReport();
	}

	internal static void HandleReport(IXbox360Controller device, in XboxGamepadInput report)
	{
		device.SetButtonState(Xbox360Button.A, report.A);
		device.SetButtonState(Xbox360Button.B, report.B);
		device.SetButtonState(Xbox360Button.X, report.X);
		device.SetButtonState(Xbox360Button.Y, report.Y);
		device.SetButtonState(Xbox360Button.Up, report.DpadUp);
		device.SetButtonState(Xbox360Button.Down, report.DpadDown);
		device.SetButtonState(Xbox360Button.Left, report.DpadLeft);
		device.SetButtonState(Xbox360Button.Right, report.DpadRight);
		device.SetButtonState(Xbox360Button.LeftShoulder, report.LeftBumper);
		device.SetButtonState(Xbox360Button.RightShoulder, report.RightBumper);
		device.SetButtonState(Xbox360Button.LeftThumb, report.LeftStickPress);
		device.SetButtonState(Xbox360Button.RightThumb, report.RightStickPress);
		device.SetButtonState(Xbox360Button.Start, report.Menu);
		device.SetButtonState(Xbox360Button.Back, report.Options);
		device.SetAxisValue(Xbox360Axis.LeftThumbX, report.LeftStickX);
		device.SetAxisValue(Xbox360Axis.LeftThumbY, report.LeftStickY);
		device.SetAxisValue(Xbox360Axis.RightThumbX, report.RightStickX);
		device.SetAxisValue(Xbox360Axis.RightThumbY, report.RightStickY);
		device.SetSliderValue(Xbox360Slider.LeftTrigger, (byte)(report.LeftTrigger >> 2));
		device.SetSliderValue(Xbox360Slider.RightTrigger, (byte)(report.RightTrigger >> 2));
	}
}
