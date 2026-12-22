using System.Threading.Tasks;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.Services;

public interface IUiInteractionService
{
	Task<string?> PickFolderAsync(string title, string? initialDirectory = null);

	Task ShowMessageAsync(string title, string message, FeedbackLevelEnum level = FeedbackLevelEnum.Info);

	void OpenDirectoryInExplorer(string directoryPath);
}