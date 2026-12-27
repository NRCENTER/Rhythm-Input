using System;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class FallbackViGEmMapper : ViGEmMapper
{
	private int previousDpadCymbals;

	private int dpadMask;

	private DrumMapping previousMode;

	public FallbackViGEmMapper(IBackendClient client)
		: base(client)
	{
	}

	protected unsafe override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
	{
		switch (command)
		{
		case 32:
			return ParseInput(data);
		case 33:
		{
			if (data.Length != sizeof(XboxGHLGuitarInput) || !ParsingUtils.TryRead<XboxGHLGuitarInput>(data, out var report))
			{
				return XboxResult.InvalidMessage;
			}
			GHLGuitarViGEmMapper.HandleReport(device, in report);
			return SubmitReport();
		}
		default:
			return XboxResult.Success;
		}
	}

	private unsafe XboxResult ParseInput(ReadOnlySpan<byte> data)
	{
		if (data.Length == sizeof(XboxGuitarInput) && ParsingUtils.TryRead<XboxGuitarInput>(data, out var value))
		{
			GuitarViGEmMapper.HandleReport(device, in value);
		}
		else
		{
			if (data.Length != sizeof(XboxDrumInput) || !ParsingUtils.TryRead<XboxDrumInput>(data, out var report))
			{
				return XboxResult.Success;
			}
			DrumsViGEmMapper.HandleReport(device, in report, ref previousDpadCymbals, ref dpadMask, ref previousMode);
		}
		return SubmitReport();
	}
}
