using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxWirelessPairing
{
	public const XboxConfigurationCommand SubCommand = XboxConfigurationCommand.WirelessPairing;

	private unsafe fixed byte pairingAddress[6];

	public ushort countryCode;

	private unsafe fixed byte unknown[6];
}
