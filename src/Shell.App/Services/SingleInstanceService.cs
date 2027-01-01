using System.IO.Pipes;
using System.Threading;

namespace Shell.App.Services;

/// <summary>
/// Ensures only one instance of the app runs per Windows session and lets a
/// second launch ask the running instance to bring its Home window and dock forward.
/// Uses a per-session named mutex and named pipe (no admin rights or registry writes).
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    public const string MutexName = @"Local\GlassDesktopUI.SingleInstance";
    public const string PipeName = @"Local\GlassDesktopUI.ActivatePipe";

    private readonly string _mutexName;
    private readonly string _pipeName;
    private readonly Action _onActivate;
    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    private Task? _listenerTask;
    private bool _disposed;

    public SingleInstanceService(string? mutexName = null, string? pipeName = null, Action? onActivate = null)
    {
        _mutexName = mutexName ?? MutexName;
        _pipeName = pipeName ?? PipeName;
        _onActivate = onActivate ?? (() => { });
    }

    /// <summary>
    /// Returns true for the first instance; false when another instance already owns the mutex.
    /// </summary>
    public bool TryAcquire()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _mutex = new Mutex(true, _mutexName, out bool createdNew);
        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
            return false;
        }

        _cts = new CancellationTokenSource();
        _listenerTask = Task.Run(ListenForActivationAsync);
        return true;
    }

    /// <summary>
    /// Called by a duplicate launch to notify the already-running instance.
    /// </summary>
    public bool SignalRunningInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".", _pipeName, PipeDirection.Out, PipeOptions.Asynchronous);
            client.Connect(2000);
            client.WriteByte(1);
            client.Flush();
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task ListenForActivationAsync()
    {
        CancellationToken token = _cts!.Token;
        while (!token.IsCancellationRequested)
        {
            NamedPipeServerStream? server = null;
            try
            {
                server = new NamedPipeServerStream(
                    _pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                _onActivate();
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                // transient pipe failure; keep listening unless cancelled
            }
            finally
            {
                server?.Dispose();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts?.Cancel();
        _cts?.Dispose();

        if (_mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Mutex was already released.
            }
            finally
            {
                _mutex.Dispose();
                _mutex = null;
            }
        }
    }
}
