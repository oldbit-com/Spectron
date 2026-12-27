using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using OldBit.Spectron.Debugger.Views;
using OldBit.Spectron.Dialogs;
using OldBit.Spectron.Emulation.Files;
using OldBit.Spectron.Emulation.TimeTravel;
using OldBit.Spectron.Extensions;
using OldBit.Spectron.Messages;
using OldBit.Spectron.Settings;
using OldBit.Spectron.ViewModels;

namespace OldBit.Spectron.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _mainViewModel;
    private readonly Dictionary<string, Window> _windows = new();

    public MainWindow(IServiceProvider services)
    {
        InitializeComponent();

        WeakReferenceMessenger.Default.Register<MainWindow, ShowAboutViewMessage>(this, (window, _) =>
            ShowDialog<AboutView>(window));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowDiskViewMessage>(this, (window, message) =>
            ShowDialog<DiskView>(window, new DiskViewModel(message.DiskDriveManager, message.DriveId)));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowDebuggerViewMessage>(this, (window, message) =>
            Show<DebuggerView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowFavoritesViewMessage>(this, (window, message) =>
            Show<FavoritesView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowGameBrowserViewMessage>(this, (window, message) =>
            Show<GameBrowserView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowKeyboardViewMessage>(this, (window, message) =>
            Show<KeyboardView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowLogViewMessage>(this, (_, message) =>
            Show<LogView>(null, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowMemoryViewMessage>(this, (window, message) =>
            Show<MemoryView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowPaletteViewMessage>(this, (window, message) =>
            Show<PaletteView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowPreferencesViewMessage>(this, (window, message) =>
        {
            var vm = ActivatorUtilities.CreateInstance<PreferencesViewModel>(services, message.Preferences, message.GamepadManager);
            var result = ShowDialog<PreferencesView, Preferences?>(window, vm);

            message.Reply(result);
        });

        WeakReferenceMessenger.Default.Register<MainWindow, ShowPrintOutputViewMessage>(this, (window, message) =>
        {
            var vm = ActivatorUtilities.CreateInstance<PrintOutputViewModel>(services, message.Printer);
            Show<PrintOutputView>(window, vm);
        });

        WeakReferenceMessenger.Default.Register<MainWindow, ShowGameDefaultsViewMessage>(this, (window, message) =>
        {
            var vm = ActivatorUtilities.CreateInstance<GameDefaultsViewModel>(services);
            vm.FileName = message.FileName;

            Show<GameDefaultsView>(window, vm);
        });

        WeakReferenceMessenger.Default.Register<MainWindow, ShowScreenshotViewMessage>(this, (window, message) =>
            Show<ScreenshotView>(window, message.ViewModel));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowSelectArchiveFileViewMessage>(this, (window, message) =>
        {
            var result = ShowDialog<SelectArchiveFileView, ArchiveEntry?>(window, new SelectArchiveFileViewModel(message.FileNames));
            message.Reply(result);
        });

        WeakReferenceMessenger.Default.Register<MainWindow, ShowTapeViewMessage>(this, (window, message) =>
            ShowDialog<TapeView>(window, new TapeViewModel(message.TapeManager)));

        WeakReferenceMessenger.Default.Register<MainWindow, ShowTimeMachineViewMessage>(this, (window, message) =>
        {
            var result = ShowDialog<TimeMachineView, TimeMachineEntry>(window, message.ViewModel);
            message.Reply(result);
        });

        WeakReferenceMessenger.Default.Register<MainWindow, ShowTrainerViewMessage>(this, (window, message) =>
            ShowDialog<TrainerView>(window, new TrainerViewModel(message.Emulator, message.PokeFile)));
    }

    private void ShowDialog<TView>(Window owner, object? viewModel = null) where TView : Window, new()
    {
        var view = new TView { DataContext = viewModel };

        view.Closed += (_, _) =>
        {
            var viewModelType = viewModel?.GetType();

            (viewModel as IDisposable)?.Dispose();

            _mainViewModel?.OnViewClosed(viewModelType);
        };

        view.ShowDialog(owner);
    }

    private async Task<TResponse?> ShowDialog<TView, TResponse>(Window owner, object? viewModel = null) where TView : Window, new()
    {
        // Workaround for tooltips not always showing in the opened dialog window
        owner.IsHitTestVisible = false;

        var view = new TView { DataContext = viewModel };

        TResponse? result;

        try
        {
            result = await view.ShowDialog<TResponse?>(owner);
        }
        finally
        {
            owner.IsHitTestVisible = true;
        }

        _mainViewModel?.OnViewClosed(viewModel?.GetType());

        (viewModel as IDisposable)?.Dispose();

        return result;
    }

    private void Show<TView>(Window? owner, object? viewModel = null) where TView : Window, new()
    {
        var viewType = typeof(TView).Name;

        if (_windows.TryGetValue(viewType, out var window))
        {
            if (viewType == nameof(KeyboardView))
            {
                window.Close();
            }
            else
            {
                window.Open(owner);
                window.Activate();
            }

            return;
        }

        window = new TView { DataContext = viewModel };

        window.Closed += (_, _) =>
        {
            if (!_windows.TryGetValue(viewType, out var closedWindow))
            {
                return;
            }

            var viewModelType = viewModel?.GetType();

            (closedWindow.DataContext as IDisposable)?.Dispose();

            _windows.Remove(viewType);

            _mainViewModel?.OnViewClosed(viewModelType);
        };

        _windows.Add(viewType, window);

        window.Open(owner);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        _mainViewModel = viewModel;
        _mainViewModel.ScreenControl = ScreenImage;
        _mainViewModel.MainMenu = MainMenu;

        viewModel.MainWindow = this;
        viewModel.NotificationManager = NotificationManager;
    }

    private void Screen_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var position = e.GetCurrentPoint(ScreenImage).Position;
        var bounds = ScreenImage.Bounds;

        _mainViewModel?.HandleMouseMoved(position, bounds);
    }

    private void Screen_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(ScreenImage);
        var bounds = ScreenImage.Bounds;

        _mainViewModel?.HandleMouseButtonStateChanged(point, bounds);
    }

    private void Screen_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var point = e.GetCurrentPoint(ScreenImage);
        var bounds = ScreenImage.Bounds;

        _mainViewModel?.HandleMouseButtonStateChanged(point, bounds);
    }
}