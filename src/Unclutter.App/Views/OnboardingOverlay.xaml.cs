using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Unclutter.App.Helpers;
using Windows.Foundation;

namespace Unclutter.App.Views;

/// <summary>One step of the tour: the element to spotlight and the text beside it.</summary>
public sealed record OnboardingStep(FrameworkElement Target, string Title, string Body);

/// <summary>
/// A short first-run tour. The window is dimmed except for the element the current step explains; the card beside it
/// has Skip and Next/Done. Place it over the page it explains, as the last child of a layout that fills the page.
/// </summary>
public sealed partial class OnboardingOverlay : UserControl
{
    private const double Gap = 12;
    private const double EdgeMargin = 16;
    private const double HolePadding = 6;

    private IReadOnlyList<OnboardingStep> _steps = [];
    private int _index;

    public OnboardingOverlay() => InitializeComponent();

    /// <summary>Raised when the tour ends, by finishing it or skipping it.</summary>
    public event EventHandler? Finished;

    public void Start(OnboardingStep[] steps)
    {
        if (steps.Length == 0)
        {
            return;
        }

        _steps = steps;
        _index = 0;
        Visibility = Visibility.Visible;
        ShowStep();
    }

    private void ShowStep()
    {
        var step = _steps[_index];
        var last = _index == _steps.Count - 1;
        Progress.Text = ResourceStrings.Format("Onboarding_Progress", _index + 1, _steps.Count);
        Title.Text = step.Title;
        Body.Text = step.Body;
        NextButton.Content = ResourceStrings.Get(last ? "Onboarding_Done" : "Onboarding_Next");
        SkipButton.Visibility = last ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(Card, step.Title);
        Layout();
        NextButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Puts the hole, its ring and the card where the current step's element is.</summary>
    private void Layout()
    {
        if (Visibility != Visibility.Visible || _steps.Count == 0 || ActualWidth == 0)
        {
            return;
        }

        var step = _steps[_index];
        var origin = step.Target.TransformToVisual(this).TransformPoint(new Point(0, 0));
        var hole = new Rect(
            Math.Max(0, origin.X - HolePadding),
            Math.Max(0, origin.Y - HolePadding),
            step.Target.ActualWidth + (2 * HolePadding),
            step.Target.ActualHeight + (2 * HolePadding));
        hole.Width = Math.Min(hole.Width, ActualWidth - hole.X);
        hole.Height = Math.Min(hole.Height, ActualHeight - hole.Y);

        DimOuter.Rect = new Rect(0, 0, ActualWidth, ActualHeight);
        DimHole.Rect = hole;
        Ring.Margin = new Thickness(hole.X, hole.Y, 0, 0);
        Ring.Width = hole.Width;
        Ring.Height = hole.Height;

        Card.Measure(new Size(Card.Width, ActualHeight));
        var cardHeight = Card.DesiredSize.Height;
        var below = hole.Bottom + Gap;
        var y = below + cardHeight + EdgeMargin <= ActualHeight
            ? below
            : hole.Y - Gap - cardHeight;
        y = Math.Clamp(y, EdgeMargin, Math.Max(EdgeMargin, ActualHeight - cardHeight - EdgeMargin));
        var x = Math.Clamp(hole.X, EdgeMargin, Math.Max(EdgeMargin, ActualWidth - Card.Width - EdgeMargin));
        Card.Margin = new Thickness(x, y, 0, 0);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Layout();

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (_index < _steps.Count - 1)
        {
            _index++;
            ShowStep();
        }
        else
        {
            End();
        }
    }

    private void OnSkipClick(object sender, RoutedEventArgs e) => End();

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        End();
    }

    private void End()
    {
        Visibility = Visibility.Collapsed;
        Finished?.Invoke(this, EventArgs.Empty);
    }
}
