using System;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class GHLGuitarViGEmMapper : ViGEmMapper
{
	private XboxGHLGuitarKeepAlive keepAlive;

	public GHLGuitarViGEmMapper(IBackendClient client)
		: base(client)
	{
		keepAlive = new XboxGHLGuitarKeepAlive(client);
		client.SendMessage<XboxGHLGuitarOutput>(XboxGHLGuitarSetPlayerLeds.Create(GetPlayerLeds()));
	}

	protected override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
	{
		if (command == 33)
		{
			return ParseInput(data);
		}
		return XboxResult.Success;
	}

	private XboxResult ParseInput(ReadOnlySpan<byte> data)
	{
		if (!ParsingUtils.TryRead<XboxGHLGuitarInput>(data, out var value))
		{
			return XboxResult.InvalidMessage;
		}
		HandleReport(device, in value);
		return SubmitReport();
	}

	private XboxGHLGuitarPlayerLeds GetPlayerLeds()
	{
		return userIndex switch
		{
			1 => XboxGHLGuitarPlayerLeds.Led1, 
			2 => XboxGHLGuitarPlayerLeds.Led2, 
			3 => XboxGHLGuitarPlayerLeds.Led3, 
			4 => XboxGHLGuitarPlayerLeds.Led4, 
			_ => XboxGHLGuitarPlayerLeds.All, 
		};
	}

	internal static void HandleReport(IXbox360Controller device, in XboxGHLGuitarInput report)
	{
		device.SetButtonState(Xbox360Button.Start, report.Pause);
		device.SetButtonState(Xbox360Button.Back, report.HeroPower);
		device.SetButtonState(Xbox360Button.LeftThumb, report.GHTV);
		device.SetButtonState(Xbox360Button.Up, report.DpadUp | report.StrumUp);
		device.SetButtonState(Xbox360Button.Down, report.DpadDown | report.StrumDown);
		device.SetButtonState(Xbox360Button.Left, report.DpadLeft);
		device.SetButtonState(Xbox360Button.Right, report.DpadRight);
		short value = (short)(report.StrumUp ? short.MaxValue : (report.StrumDown ? short.MinValue : 0));
		device.SetAxisValue(Xbox360Axis.LeftThumbY, value);
		device.SetButtonState(Xbox360Button.A, report.Black1);
		device.SetButtonState(Xbox360Button.B, report.Black2);
		device.SetButtonState(Xbox360Button.Y, report.Black3);
		device.SetButtonState(Xbox360Button.X, report.White1);
		device.SetButtonState(Xbox360Button.LeftShoulder, report.White2);
		device.SetButtonState(Xbox360Button.RightShoulder, report.White3);
		device.SetAxisValue(Xbox360Axis.RightThumbY, report.WhammyBar.ScaleToInt16());
		device.SetAxisValue(Xbox360Axis.RightThumbX, report.Tilt.ScaleToInt16());
	}

	protected override void DisposeManagedResources()
	{
		base.DisposeManagedResources();
		keepAlive?.Dispose();
		keepAlive = null;
	}
}
