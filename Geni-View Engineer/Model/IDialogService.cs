using System.Threading.Tasks;

namespace GeniView.Engineer.Model
{
    public interface IDialogService
    {
        /// <summary>
        /// Shows an open file dialog.
        /// </summary>
        /// <param name="fileName">Default file name.</param>
        /// <param name="extension">Default file extension. Example: ".txt".</param>
        /// <param name="filter">File filter. Example: "Text documents (.txt)|*.txt".</param>
        /// <returns>Returns the file name.</returns>
        string ShowOpenFileDialog(string fileName, string extension, string filter);

        /// <summary>
        /// Shows a save file dialog.
        /// </summary>
        /// <param name="fileName">Default file name.</param>
        /// <param name="extension">Default file extension. Example: ".txt".</param>
        /// <param name="filter">File filter. Example: "Text documents (.txt)|*.txt".</param>
        /// <returns>Returns the file name.</returns>
        string ShowSaveFileDialog(string fileName, string extension, string filter);

        /// <summary>
        /// Shows a message to the user.
        /// </summary>
        /// <param name="type">Type of notification.</param>
        /// <param name="message">The message to show.</param>
        /// <param name="details">Details of the message.</param>
        /// <param name="buttons">Buttons to show.</param>
        /// <returns>Returns True for positive user response, False otherwise.</returns>
        bool ShowMessageBox(NotificationTypes type, string message, string details, NotificationButtons buttons);

        /// <summary>
        /// Shows a dialog with a custom UI content.
        /// </summary>
        /// <param name="content">Content to display.</param>
        /// <returns>Returns True for positive user response, False otherwise.</returns>
        bool ShowDialog(object content);

        /// <summary>
        /// Shows a dialog with a custom UI content asynchronously.
        /// NOTE: No dialog result will be received.
        /// </summary>
        /// <param name="content"></param>
        /// <returns>Task representing the current action.</returns>
        Task ShowDialogAsync(object content);
    }
}
