using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OldBit.Spectron.Emulation.Devices.Keyboard;
using OldBit.Spectron.ViewModels;

namespace OldBit.Spectron.Tests.ViewModels;

public class KeySequenceViewModelTests
{
    private readonly KeySequencePlayer _player = new(new KeyboardState());
    private readonly KeySequenceViewModel _viewModel;
    private int _startedCount;

    public KeySequenceViewModelTests() => _viewModel = new KeySequenceViewModel(() => _player, () => _startedCount++);

    [AvaloniaFact]
    public void Play_ShouldPlayUntilCompleted()
    {
        _viewModel.PlayCommand.CanExecute(null).ShouldBeFalse();
        _viewModel.Text = "1";

        _viewModel.PlayCommand.Execute(null);

        _startedCount.ShouldBe(1);
        _viewModel.IsPlaying.ShouldBeTrue();
        _viewModel.PlayCommand.CanExecute(null).ShouldBeFalse();
        _viewModel.StopCommand.CanExecute(null).ShouldBeTrue();

        for (var i = 0; i < 12; i++)
        {
            _player.NewFrame();
        }

        Dispatcher.UIThread.RunJobs();

        _viewModel.IsPlaying.ShouldBeFalse();
        _viewModel.Status.ShouldBe("Completed");
        _viewModel.PlayCommand.CanExecute(null).ShouldBeTrue();
    }

    [AvaloniaFact]
    public void Stop_ShouldStopPlaying()
    {
        _viewModel.Text = "123";
        _viewModel.PlayCommand.Execute(null);
        _player.NewFrame();

        _viewModel.StopCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        _viewModel.IsPlaying.ShouldBeFalse();
        _viewModel.Status.ShouldBe("Stopped at 1 of 3");
    }

    [AvaloniaFact]
    public void Play_WhenTextIsInvalid_ShouldShowError()
    {
        _viewModel.Text = "1{FOO}";

        _viewModel.PlayCommand.Execute(null);

        _viewModel.Error.ShouldNotBeNull();
        _viewModel.IsPlaying.ShouldBeFalse();
        _startedCount.ShouldBe(0);

        _viewModel.Text = "1";
        _viewModel.PlayCommand.Execute(null);

        _viewModel.Error.ShouldBeNull();
    }
}
