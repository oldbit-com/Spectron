using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using CommunityToolkit.Mvvm.Input;
using OldBit.Spectron.Emulation;
using OldBit.Spectron.Emulation.Devices.Audio;
using OldBit.Spectron.ViewModels;
using OldBit.Spectron.Views;

namespace OldBit.Spectron.Tests.Views;

public class MainWindowTests : IDisposable
{
    private readonly MainWindow _mainWindow;
    private readonly MainViewModel _viewModel;

    public MainWindowTests(ITestOutputHelper output)
    {
        var servicesProvider = new TestServiceProvider(output);

        AudioManager.UseSilentAudioPlayer = true;

        _viewModel = new MainViewModelBuilder(servicesProvider)
            .WithFile("test.sna")
            .WithOpenFilePicker()
            .Build();

        _mainWindow = new MainWindow(servicesProvider.Build())
        {
            DataContext = _viewModel
        };
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _viewModel.Dispose();
    }

    [AvaloniaFact]
    public async Task ShouldExecuteLoadCommand()
    {
        var loadMenuItem = _mainWindow.FindMenuItem("Load...");

        loadMenuItem.ShouldNotBeNull();
        var command = loadMenuItem.Command.ShouldBeOfType<AsyncRelayCommand>();

        // The file is read on a background thread, so wait for the load to finish.
        await command.ExecuteAsync(null);

        _viewModel.Title.ShouldBe("Spectron - ZX Spectrum Emulator [test.sna]");
        _viewModel.Emulator.ShouldNotBeNull();

        MachineTypeShouldBeChecked("ZX Spectrum 48");
    }

    [AvaloniaFact]
    public void ShouldExecuteSaveCommand()
    {
        var saveMenuItem = _mainWindow.FindMenuItem("Save Snapshot...");

        saveMenuItem.ShouldNotBeNull();
        saveMenuItem.Command.ShouldBeOfType<AsyncRelayCommand>();

        saveMenuItem.Command.Execute(null);
    }

    [AvaloniaTheory]
    [InlineData("ZX Spectrum 16", ComputerType.Spectrum16K)]
    [InlineData("ZX Spectrum 48", ComputerType.Spectrum48K)]
    [InlineData("ZX Spectrum 128", ComputerType.Spectrum128K)]
    [InlineData("Timex Computer 2048", ComputerType.Timex2048)]
    public void ShouldChangeComputerType(string computerName, ComputerType computerType)
    {
        _mainWindow.FindMenuItem(computerName)?.Command?.Execute(computerType);
        _mainWindow.FindMenuItem(computerName)?.IsChecked.ShouldBeTrue();

        _viewModel.Emulator.ShouldNotBeNull();
        _viewModel.Emulator.ComputerType.ShouldBe(computerType);

        _viewModel.StatusBarViewModel.ComputerType.ShouldBe(computerType);

        MachineTypeShouldBeChecked(computerName);
    }

    [AvaloniaFact]
    public void MenuShortcutsShouldBeBoundToWindow()
    {
        var windowGestures = _mainWindow.KeyBindings.Select(binding => binding.Gesture).ToList();

        var menuGestures = _mainWindow.GetLogicalDescendants().OfType<MenuItem>()
            .Select(item => item.InputGesture)
            .OfType<KeyGesture>()
            .ToList();

        menuGestures.ShouldNotBeEmpty();
        menuGestures.ShouldAllBe(gesture => windowGestures.Contains(gesture));
    }

    [AvaloniaFact]
    public void WindowShortcutsShouldBeUnique()
    {
        var windowGestures = _mainWindow.KeyBindings.Select(binding => binding.Gesture).ToList();

        windowGestures.ShouldBeUnique();
    }

    private void MachineTypeShouldBeChecked(string name)
    {
        var machineMenuItem = _mainWindow.FindMenuItem("Machine");

        machineMenuItem.ShouldNotBeNull();

        machineMenuItem.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, name)).IsChecked.ShouldBeTrue();

        machineMenuItem.Items.OfType<MenuItem>()
            .Where(item => !Equals(item.Header, name)).All(item => item.IsChecked).ShouldBeFalse();
    }
}