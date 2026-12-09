using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MauY.App;

/// <summary>La molette glisse jusqu'à sa cible au lieu de sauter, au rythme de l'écran.</summary>
sealed class SmoothScroll
{
    readonly FrameworkElement owner;
    ScrollViewer? viewer;
    double target;
    TimeSpan last;
    bool moving;

    SmoothScroll(FrameworkElement owner)
    {
        this.owner = owner;
        owner.PreviewMouseWheel += OnWheel;
        // Saisir la barre de défilement ou cliquer reprend la main immédiatement.
        owner.PreviewMouseDown += (_, _) => Stop();
        owner.PreviewKeyDown += (_, _) => Stop();
    }

    public static void Attach(FrameworkElement element) => _ = new SmoothScroll(element);

    static ScrollViewer? Find(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if ((child as ScrollViewer ?? Find(child)) is { } found) return found;
        }
        return null;
    }

    void OnWheel(object sender, MouseWheelEventArgs e)
    {
        viewer ??= Find(owner);
        if (viewer is null || Keyboard.Modifiers != ModifierKeys.None) return;
        e.Handled = true;
        var from = moving ? target : viewer.VerticalOffset;
        target = Math.Clamp(from - e.Delta * 1.1, 0, viewer.ScrollableHeight);
        if (moving) return;
        moving = true;
        last = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == last) return;
        var seconds = last == TimeSpan.Zero ? 1.0 / 60 : Math.Min((now - last).TotalSeconds, 0.05);
        last = now;
        var offset = viewer!.VerticalOffset;
        var next = offset + (target - offset) * (1 - Math.Exp(-seconds * 16));
        if (Math.Abs(target - next) < 0.6 || target > viewer.ScrollableHeight && next >= viewer.ScrollableHeight)
        {
            viewer.ScrollToVerticalOffset(target);
            Stop();
        }
        else viewer.ScrollToVerticalOffset(next);
    }

    void Stop()
    {
        if (!moving) return;
        moving = false;
        CompositionTarget.Rendering -= OnFrame;
    }
}
