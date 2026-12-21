using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.ViewModels;

public sealed partial class MessageDialogViewModel : ObservableObject
{
	private readonly Action closeAction;

	public string Title { get; }
	public string Message { get; }
	public string IconText { get; }
	public bool IsError { get; }
	public bool IsWarning { get; }

	public MessageDialogViewModel(string title, string message, FeedbackLevel level, Action closeAction)
	{
		this.Title = title;
		this.Message = message;
		this.closeAction = closeAction;
		this.IsError = level == FeedbackLevel.Error;
		this.IsWarning = level == FeedbackLevel.Warning;
		this.IconText = level switch
		{
			FeedbackLevel.Error => "Error",
			FeedbackLevel.Warning => "Warning",
			_ => "Information",
		};
	}

	[RelayCommand]
	private void Close()
	{
		this.closeAction();
	}
}
