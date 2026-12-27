namespace RB4InstrumentMapper.Core.Parsing;

internal enum XboxConfigurationCommand : byte
{
	PowerOn = 0,
	Sleep = 1,
	PowerOff = 4,
	WirelessPairing = 6,
	Reset = 7
}
