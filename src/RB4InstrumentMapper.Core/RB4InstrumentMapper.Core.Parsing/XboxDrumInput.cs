using System.Runtime.InteropServices;

namespace RB4InstrumentMapper.Core.Parsing;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct XboxDrumInput
{
	public const byte CommandId = 32;

	public ushort Buttons;

	private readonly ushort pads;

	private readonly ushort cymbals;

	public byte RedPad => (byte)((pads & 0xF0) >> 4);

	public byte YellowPad => (byte)(pads & 0xF);

	public byte BluePad => (byte)((pads & 0xF000) >> 12);

	public byte GreenPad => (byte)((pads & 0xF00) >> 8);

	public byte YellowCymbal => (byte)((cymbals & 0xF0) >> 4);

	public byte BlueCymbal => (byte)(cymbals & 0xF);

	public byte GreenCymbal => (byte)((cymbals & 0xF000) >> 12);
}
