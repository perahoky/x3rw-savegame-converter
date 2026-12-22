using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.ViewModels;

public sealed partial class MessageDialogViewModel : ObservableObject
{
	private readonly Action closeAction;

	public MessageDialogViewModel(string title, string message, FeedbackLevelEnum level, Action closeAction)
	{
		this.Title = title;
		this.Message = message;
		this.closeAction = closeAction;
		this.IsError = level == FeedbackLevelEnum.Error;
		this.IsWarning = level == FeedbackLevelEnum.Warning;
		this.IconText = level switch
		{
			FeedbackLevelEnum.Error => "Error",
			FeedbackLevelEnum.Warning => "Warning",
			_ => "Information",
		};
	}

	public string Title { get; }

	public string Message { get; }

	public string IconText { get; }

	public bool IsError { get; }

	public bool IsWarning { get; }

	[RelayCommand]
	private void Close()
	{
		this.closeAction();
	}
}