using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.ViewModels;

public sealed partial class SaveRowViewModel : ObservableObject
{
	public SaveRowViewModel(SaveRow model)
	{
		this.Model = model;
	}

	public SaveRow Model { get; }

	[ObservableProperty]
	public partial bool IsSelected { get; set; }

	public string Name => this.Model.Name;

	public string Modified => this.Model.Modified;

	public string SizeDisplay => string.Create(CultureInfo.InvariantCulture, $"{this.Model.SizeMb:F1} MB");

	public string Sector => this.Model.Sector;

	public string Status => this.Model.Status;

	public SaveKindEnum Kind => this.Model.Kind;

	public bool IsStock => this.Model.Kind.IsStock();

	public bool IsX3rw => this.Model.Kind == SaveKindEnum.X3rw;

	public bool IsNative => this.Model.Kind.IsNative();

	public bool IsError => this.Model.Kind == SaveKindEnum.Error;
}