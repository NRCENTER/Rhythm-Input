using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxWirelessLegacyDeviceConnect
{
	public const byte CommandId = 34;

	public const int MinimumLength = 6;

	public byte UserIndex;

	public XboxWirelessLegacyDeviceType DeviceType;

	private ushort vendorId;

	private byte unknown;

	private byte xinputSubype;

	private unsafe fixed char name[124];

	public ushort VendorId => (ushort)(((vendorId & 0xFF) << 8) | ((vendorId & 0xFF00) >> 8));

	public XInputDeviceSubtype XInputSubType => (XInputDeviceSubtype)(xinputSubype & 0x7F);

	public unsafe static bool TryParse(ReadOnlySpan<byte> buffer, out XboxWirelessLegacyDeviceConnect connectInfo)
	{
		connectInfo = default(XboxWirelessLegacyDeviceConnect);
		if (buffer.Length < 6)
		{
			return false;
		}
		Span<byte> destination = new Span<byte>(Unsafe.AsPointer(ref connectInfo), sizeof(XboxWirelessLegacyDeviceConnect));
		if (buffer.Length > sizeof(XboxWirelessLegacyDeviceConnect))
		{
			buffer = buffer.Slice(0, sizeof(XboxWirelessLegacyDeviceConnect));
		}
		return buffer.TryCopyTo(destination);
	}
}
