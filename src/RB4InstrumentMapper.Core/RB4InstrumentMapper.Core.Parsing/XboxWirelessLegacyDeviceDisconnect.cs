using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxWirelessLegacyDeviceDisconnect
{
	public const byte CommandId = 35;

	public byte UserIndex;
}
