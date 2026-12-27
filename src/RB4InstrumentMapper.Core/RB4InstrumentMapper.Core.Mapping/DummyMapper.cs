using System;
using RB4InstrumentMapper.Core.Parsing;

namespace RB4InstrumentMapper.Core.Mapping;

internal class DummyMapper : DeviceMapper
{
	public DummyMapper(IBackendClient client)
		: base(client)
	{
	}

	public override void ResetReport()
	{
	}

	protected override void MapGuideButton(bool pressed)
	{
	}

	protected override XboxResult OnMessageReceived(byte command, ReadOnlySpan<byte> data)
	{
		return XboxResult.Success;
	}
}
