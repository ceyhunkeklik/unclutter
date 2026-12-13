using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.Core;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Elevation;

namespace Unclutter.App.Services.Elevation;

/// <summary>
/// Starts the elevated helper when it is first needed and talks to it over a named pipe that only the helper can
/// open. See docs/privilege-separation.md.
/// </summary>
public sealed class ElevatedHelperClient(UnclutterOptions options, ILogger<ElevatedHelperClient> logger) : IElevatedHelper, IDisposable
{
    /// <summary>How long the helper has to connect after the user answered the UAC prompt.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Windows' error code when the user says no in the UAC prompt.</summary>
    private const int ErrorCancelled = 1223;

    private readonly SemaphoreSlim _startLock = new(1, 1);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<int, TaskCompletionSource<HelperResponse>> _pending = new();
    private NamedPipeServerStream? _pipe;
    private int _nextId;

    public async Task<UninstallResult> UninstallAsync(InstalledApp app, bool withWindow, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _nextId);
        var response = await SendAsync(new UninstallRequest(id, app.Id, withWindow, HelperSettings.From(options)), cancellationToken);
        return response is UninstallResponse { Result: var result } ? result : throw Unexpected(response);
    }

    public async Task<CleanupResult> CleanAsync(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _nextId);
        var response = await SendAsync(new CleanRequest(id, items, HelperSettings.From(options)), CancellationToken.None);
        return response is CleanResponse { Result: var result } ? result : throw Unexpected(response);
    }

    public void Dispose()
    {
        // Closing the pipe makes the helper exit.
        _pipe?.Dispose();
        _startLock.Dispose();
        _writeLock.Dispose();
    }

    private static InvalidOperationException Unexpected(HelperResponse response) =>
        new(response is ErrorResponse error ? error.Message : $"The helper sent an unexpected {response.GetType().Name}.");

    private async Task<HelperResponse> SendAsync(HelperRequest request, CancellationToken cancellationToken)
    {
        var pipe = await EnsureStartedAsync();
        var answer = new TaskCompletionSource<HelperResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[request.Id] = answer;
        try
        {
            await WriteAsync(pipe, request);

            // Cancelling only stops waiting for the uninstaller, as it does without the helper.
            await using var registration = cancellationToken.Register(() => _ = WriteAsync(pipe, new CancelRequest(request.Id)));
            return await answer.Task;
        }
        finally
        {
            _pending.TryRemove(request.Id, out _);
        }
    }

    private async Task WriteAsync(NamedPipeServerStream pipe, HelperRequest request)
    {
        await _writeLock.WaitAsync();
        try
        {
            await HelperChannel.WriteAsync(pipe, request, CancellationToken.None);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task<NamedPipeServerStream> EnsureStartedAsync()
    {
        await _startLock.WaitAsync();
        try
        {
            if (_pipe is { IsConnected: true } connected)
            {
                return connected;
            }

            _pipe?.Dispose();
            _pipe = null;
            var name = $"Unclutter.Helper.{Guid.NewGuid():N}";
            var pipe = CreatePipe(name);
            try
            {
                using var helper = StartHelper(name);
                using var timeout = new CancellationTokenSource(ConnectTimeout);
                await pipe.WaitForConnectionAsync(timeout.Token);
                if (NativePipes.ClientProcessId(pipe.SafePipeHandle) != helper.Id)
                {
                    throw new IOException("Another process connected to the helper's pipe.");
                }

                logger.LogInformation("Elevated helper {ProcessId} started", helper.Id);
            }
            catch
            {
                await pipe.DisposeAsync();
                throw;
            }

            _pipe = pipe;
            _ = ReadResponsesAsync(pipe);
            return pipe;
        }
        catch (OperationCanceledException ex)
        {
            throw new TimeoutException("The helper did not start in time.", ex);
        }
        finally
        {
            _startLock.Release();
        }
    }

    /// <summary>
    /// A pipe for one client: the current user and elevated administrators may open it, network logons may not.
    /// Only the first instance of the name can be created, so no other process can take it.
    /// </summary>
    private static NamedPipeServerStream CreatePipe(string name)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var security = new PipeSecurity();
        var access = PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize;
        security.AddAccessRule(new PipeAccessRule(identity.User!, access, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), access, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        return NamedPipeServerStreamAcl.Create(
            name,
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
            inBufferSize: 0,
            outBufferSize: 0,
            security);
    }

    /// <summary>Starts this program as the helper; Windows shows the UAC prompt.</summary>
    private static Process StartHelper(string pipeName)
    {
        // A packaged copy (Microsoft Store) starts through its execution alias; see PackageIdentity.ExecutionAlias.
        var program = PackageIdentity.ExecutionAlias
            ?? Environment.ProcessPath
            ?? throw new InvalidOperationException("The program path is not known.");
        try
        {
            return Process.Start(new ProcessStartInfo(program, $"{ElevatedHelperServer.Switch} {pipeName} {Environment.ProcessId}")
            {
                UseShellExecute = true,
                Verb = "runas",
            }) ?? throw new InvalidOperationException("The helper did not start.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            throw new ElevationDeclinedException();
        }
    }

    private async Task ReadResponsesAsync(NamedPipeServerStream pipe)
    {
        Exception reason = new IOException("The helper closed the connection.");
        try
        {
            while (await HelperChannel.ReadResponseAsync(pipe, CancellationToken.None) is { } response)
            {
                if (_pending.TryGetValue(response.Id, out var answer))
                {
                    answer.TrySetResult(response);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            reason = ex;
        }

        logger.LogWarning("The elevated helper stopped: {Reason}", reason.Message);
        await pipe.DisposeAsync();
        foreach (var answer in _pending.Values)
        {
            answer.TrySetException(reason is IOException ? reason : new IOException(reason.Message, reason));
        }
    }
}
