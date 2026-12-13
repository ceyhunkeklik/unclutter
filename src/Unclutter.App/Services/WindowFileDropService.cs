using System.Runtime.InteropServices;

namespace Unclutter.App.Services;

/// <summary>
/// Accepts files dropped onto the main window through the classic shell drop message.
/// </summary>
/// <remarks>
/// Windows blocks drag and drop from a normal Explorer window into an app that runs as administrator.
/// Allowing the shell's drop messages through the message filter lets such drops reach the window.
/// </remarks>
public sealed class WindowFileDropService
{
    private const uint WmDropFiles = 0x0233;
    private const uint WmCopyData = 0x004A;
    private const uint WmCopyGlobalData = 0x0049;
    private const uint MsgFltAllow = 1;
    private const uint QueryFileCount = 0xFFFFFFFF;
    private const int MaxPath = 32767;

    private SubclassProc? _subclassProc;

    /// <summary>Raised on the UI thread with the path of the first dropped item.</summary>
    public event EventHandler<string>? FileDropped;

    public void Attach(nint hwnd)
    {
        if (_subclassProc is not null)
        {
            return;
        }

        ChangeWindowMessageFilterEx(hwnd, WmDropFiles, MsgFltAllow, IntPtr.Zero);
        ChangeWindowMessageFilterEx(hwnd, WmCopyData, MsgFltAllow, IntPtr.Zero);
        ChangeWindowMessageFilterEx(hwnd, WmCopyGlobalData, MsgFltAllow, IntPtr.Zero);
        DragAcceptFiles(hwnd, true);

        _subclassProc = OnWindowMessage;
        SetWindowSubclass(hwnd, _subclassProc, 1, 0);
    }

    private nint OnWindowMessage(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (message != WmDropFiles)
        {
            return DefSubclassProc(hwnd, message, wParam, lParam);
        }

        try
        {
            if (DragQueryFile(wParam, QueryFileCount, null, 0) > 0)
            {
                var buffer = new char[MaxPath];
                var length = DragQueryFile(wParam, 0, buffer, (uint)buffer.Length);
                FileDropped?.Invoke(this, new string(buffer, 0, (int)length));
            }
        }
        finally
        {
            DragFinish(wParam);
        }

        return 0;
    }

    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam, nuint id, nuint data);

    [DllImport("user32.dll")]
    private static extern bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint changeFilterStruct);

    [DllImport("shell32.dll")]
    private static extern void DragAcceptFiles(nint hwnd, bool accept);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "DragQueryFileW")]
    private static extern uint DragQueryFile(nint hDrop, uint index, [Out] char[]? file, uint length);

    [DllImport("shell32.dll")]
    private static extern void DragFinish(nint hDrop);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);
}
