using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly struct XboxArrival
{
	public const byte CommandId = 2;

	public readonly ulong SerialNumber;

	public readonly ushort VendorId;

	public readonly ushort ProductId;

	private readonly ulong ignored1;

	private readonly ulong ignored2;
}
