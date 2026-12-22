using System.Diagnostics;
using System.Globalization;
using Avalonia.Threading;
using IndoWildWater.Core.Gameplay;

namespace IndoWildWater.UI;

/// <summary>Measures frames in the real window during a run and reports one line, for the heads' <c>bench</c> option.</summary>
public sealed class Bench
{
    private readonly List<double> _frames = [];
    private readonly List<double> _busy = [];
    private readonly Stopwatch _clock = new();
    private readonly double _seconds;
    private double _last;
    private bool _hooked;
    private int _young;
    private int _old;
    private long _allocated;

    private readonly Action<string> _report;

    private Bench(double seconds, Action<string> report) => (_seconds, _report) = (seconds, report);

    public static void Start(double seconds, Action<string> report) => DispatcherTimer.Run(new Bench(seconds, report).Look, TimeSpan.FromMilliseconds(100));

    private bool Look()
    {
        // Without a run to wait for, it is the jetty that is measured.
        if (Shell.Current is not { } shell || (App.StartWith is null ? !shell.View.IsRendering : shell.Session?.Run.Phase != RunPhase.Running))
        {
            return true;
        }

        if (!_hooked)
        {
            _hooked = true;
            _clock.Start();
            (_young, _old) = (GC.CollectionCount(0), GC.CollectionCount(2));
            _allocated = GC.GetTotalAllocatedBytes();
            shell.View.Frame += (_, _) =>
            {
                double now = _clock.Elapsed.TotalMilliseconds;
                _frames.Add(now - _last);
                _last = now;
                // Runs as soon as the interface thread is done with this frame.
                Dispatcher.UIThread.Post(() => _busy.Add(_clock.Elapsed.TotalMilliseconds - now), DispatcherPriority.Send);
            };
        }

        if (_clock.Elapsed.TotalSeconds < _seconds)
        {
            return true;
        }

        double[] busy = [.. _busy.Order()];
        double[] sorted = [.. _frames.Skip(1).Order()];
        _report(string.Create(CultureInfo.InvariantCulture,
            $"{shell.Session?.Run.Arena.Id ?? "jetty"} {shell.Quality.Level}: {sorted.Length / _seconds:0.0} fps, median {sorted[sorted.Length / 2]:0.0} ms, 95% under {sorted[(int)(sorted.Length * 0.95)]:0.0} ms, busy {busy[busy.Length / 2]:0.0} ms (95% under {busy[(int)(busy.Length * 0.95)]:0.0}), late {_frames.Count(f => f > 22) * 100.0 / _frames.Count:0}%, scale {shell.View.RenderScale:0.00}, GC {GC.CollectionCount(0) - _young}/{GC.CollectionCount(2) - _old}, {(GC.GetTotalAllocatedBytes() - _allocated) / 1024.0 / _frames.Count:0} KB per frame, {shell.View.Renderer?.AdapterName}, {shell.View.Renderer?.Capabilities.Backend}, GPU {shell.View.Renderer?.Stats.GpuTimeMs:0.0} ms"));
        return false;
    }
}
