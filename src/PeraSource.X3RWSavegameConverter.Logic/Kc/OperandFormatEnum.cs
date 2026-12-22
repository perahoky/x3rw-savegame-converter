namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public enum OperandFormatEnum : byte
{
	None = 0,
	SignedByte,     // 'b'
	SignedShort,    // 'h'
	UnsignedShort,  // 'H'
	SignedInt,      // 'i'
	StringOffset,   // 's'
	JumpTarget,     // 't'
	CallTarget,     // 'c'
	NativeName,     // 'n'
	DoubleRaw,      // 'd'
}