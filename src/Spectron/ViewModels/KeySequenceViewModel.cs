using System;
using System.Collections.Generic;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OldBit.Spectron.Emulation.Devices.Keyboard;

namespace OldBit.Spectron.ViewModels;

/// <summary>
/// Plays the entered text as key presses on the emulated keyboard.
/// </summary>
/// <param name="getPlayer">Gets the player of the current emulator, which changes when a file is loaded.</param>
/// <param name="onStarted">Called after the sequence has started.</param>
public partial class KeySequenceViewModel(Func<KeySequencePlayer?> getPlayer, Action onStarted) : ObservableObject
{
    private KeySequencePlayer? _player;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IgnoreWhitespace { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsPlaying { get; private set; }

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    private bool CanPlay => !IsPlaying && !string.IsNullOrEmpty(Text);

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        Status = string.Empty;
        Error = null;

        IReadOnlyList<KeySequenceStep> steps;

        try
        {
            steps = KeySequenceParser.Parse(Text, IgnoreWhitespace);
        }
        catch (FormatException ex)
        {
            Error = ex.Message;
            return;
        }

        var player = getPlayer();

        if (player == null || steps.Count == 0)
        {
            return;
        }

        _player?.ProgressChanged -= OnProgressChanged;
        _player = player;
        _player.ProgressChanged += OnProgressChanged;

        _player.Start(steps);
        UpdateProgress();

        onStarted();
    }

    [RelayCommand(CanExecute = nameof(IsPlaying))]
    private void Stop() => _player?.Stop();

    // Can be raised on the emulator thread
    private void OnProgressChanged() => Dispatcher.UIThread.Post(UpdateProgress);

    private void UpdateProgress()
    {
        if (_player == null)
        {
            return;
        }

        var (isPlaying, position, count) = _player.Progress;

        IsPlaying = isPlaying;
        Status = isPlaying ? $"Playing {position} of {count}" :
            position == count ? "Completed" : $"Stopped at {position} of {count}";
    }
}
