using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly struct XboxStatus
{
	public const byte CommandId = 3;

	private readonly byte status;

	public bool Connected => (status & 0xC0) != 0;

	public XboxBatteryType BatteryType => (XboxBatteryType)((status & 0xC) >> 2);

	public XboxBatteryLevel BatteryLevel => (XboxBatteryLevel)(status & 3);
}
