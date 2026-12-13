namespace Unclutter.App.Helpers;

/// <summary>
/// Wraps the UI thread's synchronization context so that an exception thrown by an <c>async void</c> method
/// (such as an event handler) is reported instead of ending the process. WinUI does not raise
/// <c>Application.UnhandledException</c> for those.
/// </summary>
internal sealed class ErrorCatchingSynchronizationContext(SynchronizationContext inner, Action<Exception> onError)
    : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => inner.Post(Run, (d, state));

    public override void Send(SendOrPostCallback d, object? state) => inner.Send(Run, (d, state));

    public override SynchronizationContext CreateCopy() => new ErrorCatchingSynchronizationContext(inner.CreateCopy(), onError);

    private void Run(object? callback)
    {
        var (d, state) = ((SendOrPostCallback, object?))callback!;
        try
        {
            d(state);
        }
        catch (Exception ex)
        {
            onError(ex);
        }
    }
}
