using System.Collections.Generic;
using System.Windows.Input;
using Avalonia;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace PeraSource.X3RWSavegameConverter.Behaviors;

public static class FileDropBehavior
{
	public static readonly AttachedProperty<ICommand?> CommandProperty =
		AvaloniaProperty.RegisterAttached<InputElement, ICommand?>(
			"Command",
			typeof(FileDropBehavior));

	static FileDropBehavior()
	{
		CommandProperty.Changed.AddClassHandler<InputElement>(OnCommandChanged);
	}

	public static ICommand? GetCommand(InputElement element) => element.GetValue(CommandProperty);

	public static void SetCommand(InputElement element, ICommand? value)
	{
		element.SetValue(CommandProperty, value);
	}

	private static void OnCommandChanged(InputElement element, AvaloniaPropertyChangedEventArgs e)
	{
		element.RemoveHandler(DragDrop.DragOverEvent, OnDragOver);
		element.RemoveHandler(DragDrop.DropEvent, OnDrop);

		if (e.NewValue is ICommand)
		{
			DragDrop.SetAllowDrop(element, true);
			element.AddHandler(DragDrop.DragOverEvent, OnDragOver);
			element.AddHandler(DragDrop.DropEvent, OnDrop);
		}
	}

	private static void OnDragOver(object? sender, DragEventArgs e)
	{
		var files = e.DataTransfer.TryGetFiles();
		e.DragEffects = files is not null && files.Length > 0
			? DragDropEffects.Copy
			: DragDropEffects.None;
	}

	private static void OnDrop(object? sender, DragEventArgs e)
	{
		if (sender is not InputElement element)
		{
			return;
		}

		var command = GetCommand(element);
		if (command is null)
		{
			return;
		}

		var files = e.DataTransfer.TryGetFiles();
		if (files is null || files.Length == 0)
		{
			return;
		}

		var paths = new List<string>(files.Length);
		foreach (var item in files)
		{
			var localPath = item.TryGetLocalPath();
			if (!string.IsNullOrWhiteSpace(localPath))
			{
				paths.Add(localPath);
			}
		}

		if (paths.Count > 0 && command.CanExecute(paths))
		{
			command.Execute(paths);
		}
	}
}
