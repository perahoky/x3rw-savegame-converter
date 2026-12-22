namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public static class SaveKindExtensions
{
	public static bool IsStock(this SaveKindEnum kind) => kind is SaveKindEnum.StockTc or SaveKindEnum.StockAp or SaveKindEnum.StockFl;

	public static bool IsNative(this SaveKindEnum kind) => kind is SaveKindEnum.NativeTc or SaveKindEnum.NativeAp or SaveKindEnum.NativeFl;

	public static SaveEditionEnum? TryGetEdition(this SaveKindEnum kind) => kind switch
	{
		SaveKindEnum.StockTc or SaveKindEnum.NativeTc => SaveEditionEnum.TC,
		SaveKindEnum.StockAp or SaveKindEnum.NativeAp => SaveEditionEnum.AP,
		SaveKindEnum.StockFl or SaveKindEnum.NativeFl => SaveEditionEnum.FL,
		_ => null,
	};

	public static SaveKindEnum ForStock(SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => SaveKindEnum.StockTc,
		SaveEditionEnum.AP => SaveKindEnum.StockAp,
		SaveEditionEnum.FL => SaveKindEnum.StockFl,
		_ => SaveKindEnum.Unknown,
	};

	public static SaveKindEnum ForNative(SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => SaveKindEnum.NativeTc,
		SaveEditionEnum.AP => SaveKindEnum.NativeAp,
		SaveEditionEnum.FL => SaveKindEnum.NativeFl,
		_ => SaveKindEnum.Unknown,
	};
}