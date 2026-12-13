using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Unclutter.App.Services.Elevation;

namespace Unclutter.App;

/// <summary>
/// Starts the app, or the elevated helper when started with its switch. The helper loads no XAML and opens no window.
/// </summary>
public static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == ElevatedHelperServer.Switch)
        {
            return ElevatedHelperServer.Run(args[1], args[2]);
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(callback =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
        return 0;
    }
}
