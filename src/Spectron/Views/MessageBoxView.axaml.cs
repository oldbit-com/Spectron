using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Material.Icons;

namespace OldBit.Spectron.Views;

public enum MessageBoxIcon
{
    Error,
    Warning,
}

public partial class MessageBoxView : Window
{
    public MessageBoxView() => InitializeComponent();

    public MessageBoxView(string title, string message, MessageBoxIcon icon) : this()
    {
        Title = title;
        MessageText.Text = message;

        var (kind, brushKey) = icon switch
        {
            MessageBoxIcon.Error => (MaterialIconKind.CloseCircle, "SpectrumBrightRed"),
            _ => (MaterialIconKind.Alert, "SpectrumYellow"),
        };

        MessageIcon.Kind = kind;
        MessageIcon.Foreground = this.FindResource(brushKey) as IBrush;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        OkButton.Focus();
    }

    private void OkButton_OnClick(object? sender, RoutedEventArgs e) => Close();
}
