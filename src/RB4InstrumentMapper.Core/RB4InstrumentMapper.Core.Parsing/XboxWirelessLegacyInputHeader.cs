using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxWirelessLegacyInputHeader
{
	public const byte CommandId = 32;

	public ushort Buttons;

	public byte UserIndex;

	public XboxWirelessLegacyDeviceType DeviceType;
}
