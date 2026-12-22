namespace PeraSource.X3RWSavegameConverter.Logic.Remapping;

public readonly record struct MethodFrame(int Start, int End, uint FrameLocals, uint Argc);