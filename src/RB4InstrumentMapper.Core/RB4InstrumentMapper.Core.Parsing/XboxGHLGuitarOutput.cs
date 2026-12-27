using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxGHLGuitarOutput
{
	public const byte CommandId = 34;

	public byte SubCommand;

	public unsafe fixed byte Data[7];
}
