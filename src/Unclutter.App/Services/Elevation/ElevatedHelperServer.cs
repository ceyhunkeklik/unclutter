using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.RegularExpressions;
using Serilog;
using Unclutter.Core;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Cleanup;
using Unclutter.Engine.Elevation;
using Unclutter.Engine.Paths;
using Unclutter.Engine.Platform;
using Unclutter.Engine.Uninstall;

namespace Unclutter.App.Services.Elevation;

/// <summary>
/// The elevated helper: this program started with <see cref="Switch"/>. It opens no window, talks only to the
/// process that started it, does only what <see cref="HelperRequestHandler"/> allows, and exits when that process
/// closes the pipe or exits. See docs/privilege-separation.md.
/// </summary>
public static partial class ElevatedHelperServer
{
    public const string Switch = "--elevated-helper";

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    public static int Run(string pipeName, string parentId)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(SettingsService.DataFolder, "Logs", "helper-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();
        try
        {
            if (!PipeName().IsMatch(pipeName) || !int.TryParse(parentId, out var parent))
            {
                Log.Error("Refused to start: the arguments are not valid");
                return 2;
            }

            return RunAsync(pipeName, parent).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The elevated helper failed");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static async Task<int> RunAsync(string pipeName, int parentId)
    {
        using var parent = Process.GetProcessById(parentId);
        if (!PathUtil.AreSame(parent.MainModule?.FileName, Environment.ProcessPath))
        {
            Log.Error("Refused to start: process {ProcessId} is not Unclutter", parentId);
            return 2;
        }

        await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        using (var timeout = new CancellationTokenSource(ConnectTimeout))
        {
            await pipe.ConnectAsync(timeout.Token);
        }

        if (NativePipes.ServerProcessId(pipe.SafePipeHandle) != parentId)
        {
            Log.Error("Refused to work: the pipe does not belong to process {ProcessId}", parentId);
            return 2;
        }

        Log.Information("Elevated helper started for process {ProcessId}", parentId);
        var handler = CreateHandler();
        var running = new ConcurrentDictionary<int, CancellationTokenSource>();
        var writeLock = new SemaphoreSlim(1, 1);
        using var stop = new CancellationTokenSource();
        _ = parent.WaitForExitAsync(stop.Token).ContinueWith(_ => stop.Cancel(), TaskScheduler.Default);

        try
        {
            while (await HelperChannel.ReadRequestAsync(pipe, stop.Token) is { } request)
            {
                switch (request)
                {
                    case CancelRequest cancel:
                        if (running.TryGetValue(cancel.Id, out var source))
                        {
                            await source.CancelAsync();
                        }

                        break;

                    case UninstallRequest uninstall:
                        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                        running[uninstall.Id] = cancellation;
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await Answer(pipe, writeLock, uninstall.Id, async () =>
                                {
                                    Log.Information("Uninstalling {AppId}, with window: {WithWindow}", uninstall.AppId, uninstall.WithWindow);
                                    var result = await handler.UninstallAsync(uninstall, cancellation.Token);
                                    Log.Information(
                                        "Uninstall of {AppId} finished: {Outcome}, exit code {ExitCode}, command {Command}",
                                        uninstall.AppId, result.Outcome, result.ExitCode, result.Command);
                                    return new UninstallResponse(uninstall.Id, result);
                                });
                            }
                            finally
                            {
                                running.TryRemove(uninstall.Id, out _);
                                cancellation.Dispose();
                            }
                        });
                        break;

                    case CleanRequest clean:
                        _ = Task.Run(() => Answer(pipe, writeLock, clean.Id, () =>
                        {
                            Log.Information("Removing {Count} leftovers", clean.Items.Count);
                            var result = handler.Clean(clean, stop.Token);
                            foreach (var item in result.Removed)
                            {
                                Log.Information("Removed {Kind}: {Path}", item.Kind, item.Path);
                            }

                            foreach (var failed in result.Failed)
                            {
                                Log.Warning("Did not remove {Kind} ({Reason}): {Path}", failed.Item.Kind, failed.Reason, failed.Item.Path);
                            }

                            return Task.FromResult<HelperResponse>(new CleanResponse(clean.Id, result));
                        }));
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            Log.Information("Unclutter exited");
        }
        catch (InvalidDataException ex)
        {
            Log.Error(ex, "Refused a message that is not valid; stopping");
            return 2;
        }

        Log.Information("Elevated helper stopped");
        return 0;
    }

    private static async Task Answer(Stream pipe, SemaphoreSlim writeLock, int id, Func<Task<HelperResponse>> work)
    {
        HelperResponse response;
        try
        {
            response = await work();
        }
        catch (HelperRefusedException ex)
        {
            Log.Warning("Refused request {Id}: {Reason}", id, ex.Message);
            response = new ErrorResponse(id, ex.Message);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Request {Id} failed", id);
            response = new ErrorResponse(id, ex.Message);
        }

        await writeLock.WaitAsync();
        try
        {
            await HelperChannel.WriteAsync(pipe, response, CancellationToken.None);
        }
        catch (IOException)
        {
            // Unclutter closed the pipe; nothing is waiting for the answer.
        }
        finally
        {
            writeLock.Release();
        }
    }

    /// <summary>The same engine the window uses, reading the apps and settings itself.</summary>
    private static HelperRequestHandler CreateHandler()
    {
        var options = new UnclutterOptions();
        var fileSystem = new WindowsFileSystem();
        var inventory = new RegistryAppInventory(new WindowsRegistry(), options);
        var runner = new UninstallRunner(new JobProcessRunner(), new WindowsPackageManager(), inventory, new QuietCommandBuilder(fileSystem), options);
        var cleanup = new CleanupService(new WindowsRecycleBin(), new WindowsRegistryWriter(), fileSystem, options, TimeProvider.System);
        return new HelperRequestHandler(inventory, runner, cleanup, options, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    [GeneratedRegex("^Unclutter\\.Helper\\.[0-9a-f]{32}$")]
    private static partial Regex PipeName();
}
