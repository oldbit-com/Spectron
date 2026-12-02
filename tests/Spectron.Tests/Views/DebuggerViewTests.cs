using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using OldBit.Spectron.Debugger.Views;

namespace OldBit.Spectron.Tests.Views;

public class DebuggerViewTests
{
    [AvaloniaTheory]
    [InlineData("Pause [F2]")]
    [InlineData("Resume [F5]")]
    [InlineData("Step Over [F10]")]
    [InlineData("Step Into [F11]")]
    [InlineData("Step Out [Shift+F11]")]
    public void ToolbarToolTipsShouldIncludeShortcut(string expectedToolTip)
    {
        Application.Current!.Resources["SpectrumFont"] = FontFamily.Default;

        var view = new DebuggerView();

        var toolTips = view.GetLogicalDescendants().OfType<Button>()
            .Select(ToolTip.GetTip)
            .OfType<string>();

        toolTips.ShouldContain(expectedToolTip);
    }
}
