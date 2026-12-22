using System.Runtime.InteropServices;

namespace KreatonPackages;

/// <summary>One window per user session: a second launch asks the first to come to the front, and exits.</summary>
internal sealed class SingleInstance : IDisposable
{
    const string Id = @"Local\KreatonPackages-SingleInstance";

    readonly Mutex _mutex;
    readonly EventWaitHandle _activate = new(false, EventResetMode.AutoReset, Id + "-Activate");
    RegisteredWaitHandle? _wait;

    public bool IsFirst { get; }

    public SingleInstance()
    {
        // The mutex only has to exist; Windows removes it when the process ends, even after a crash.
        _mutex = new Mutex(false, Id, out bool created);
        IsFirst = created;
    }

    /// <summary>Runs <paramref name="onActivate"/>, on a background thread, each time the app is started again.</summary>
    public void Listen(Action onActivate) =>
        _wait = ThreadPool.RegisterWaitForSingleObject(_activate, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void ActivateFirst()
    {
        AllowSetForegroundWindow(-1);   // Windows only lets the app just started hand over the foreground
        _activate.Set();
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _activate.Dispose();
        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
}
