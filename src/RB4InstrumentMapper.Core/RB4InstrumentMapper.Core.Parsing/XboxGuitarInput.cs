using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxGuitarInput
{
	public const byte CommandId = 32;

	public ushort Buttons;

	public byte Tilt;

	public byte WhammyBar;

	public byte PickupSwitch;

	public byte UpperFrets;

	public byte LowerFrets;

	private readonly byte unk1;

	private readonly byte unk2;

	private readonly byte unk3;

	public bool Green => ((UpperFrets | LowerFrets) & 1) != 0;

	public bool Red => ((UpperFrets | LowerFrets) & 2) != 0;

	public bool Yellow => ((UpperFrets | LowerFrets) & 4) != 0;

	public bool Blue => ((UpperFrets | LowerFrets) & 8) != 0;

	public bool Orange => ((UpperFrets | LowerFrets) & 0x10) != 0;

	public bool LowerFretsPressed => LowerFrets != 0;
}
