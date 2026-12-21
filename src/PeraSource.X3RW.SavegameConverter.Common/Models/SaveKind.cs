namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public enum SaveKind
{
	StockTc,
	StockAp,
	StockFl,
	NativeTc,
	NativeAp,
	NativeFl,
	X3rw,
	Unknown,
	Error,
}

public static class SaveKindExtensions
{
	public static bool IsStock(this SaveKind kind) => kind is SaveKind.StockTc or SaveKind.StockAp or SaveKind.StockFl;

	public static bool IsNative(this SaveKind kind) => kind is SaveKind.NativeTc or SaveKind.NativeAp or SaveKind.NativeFl;

	public static SaveEdition? TryGetEdition(this SaveKind kind) => kind switch
	{
		SaveKind.StockTc or SaveKind.NativeTc => SaveEdition.Tc,
		SaveKind.StockAp or SaveKind.NativeAp => SaveEdition.Ap,
		SaveKind.StockFl or SaveKind.NativeFl => SaveEdition.Fl,
		_ => null,
	};

	public static SaveKind ForStock(SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => SaveKind.StockTc,
		SaveEdition.Ap => SaveKind.StockAp,
		SaveEdition.Fl => SaveKind.StockFl,
		_ => SaveKind.Unknown,
	};

	public static SaveKind ForNative(SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => SaveKind.NativeTc,
		SaveEdition.Ap => SaveKind.NativeAp,
		SaveEdition.Fl => SaveKind.NativeFl,
		_ => SaveKind.Unknown,
	};
}
