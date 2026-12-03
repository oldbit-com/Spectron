using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using OldBit.Spectron.Views;

namespace OldBit.Spectron.Dialogs;

public class MessageDialogs : IMessageDialogs
{
    public Task Error(string message, string title = "Error") =>
        ShowMessageDialog(new MessageBoxView(title, message, MessageBoxIcon.Error));

    public Task Warning(string message, string title = "Warning") =>
        ShowMessageDialog(new MessageBoxView(title, message, MessageBoxIcon.Warning));

    private static Window? GetActiveWindow()
    {
        var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

        return lifetime?.Windows.FirstOrDefault(x => x.IsActive);
    }

    private static async Task ShowMessageDialog(MessageBoxView messageBox)
    {
        var activeWindow = GetActiveWindow();

        if (activeWindow != null)
        {
            await messageBox.ShowDialog(activeWindow);
        }
        else
        {
            var closed = new TaskCompletionSource();
            messageBox.Closed += (_, _) => closed.TrySetResult();
            messageBox.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            messageBox.Show();

            await closed.Task;
        }
    }
}
