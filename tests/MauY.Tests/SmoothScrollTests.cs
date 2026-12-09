using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using MauY.App;

namespace MauY.Tests;

public class SmoothScrollTests
{
    /// <summary>Appelé par WindowTests : WPF n'admet qu'une application, sur un seul thread.</summary>
    internal static void LaMoletteGlisseJusquALaCible()
    {
                var list = new ListBox { ItemsSource = Enumerable.Range(0, 500).ToList() };
                VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
                var window = new Window { Content = list, Width = 300, Height = 400, Left = -2000, ShowInTaskbar = false, ShowActivated = false };
                window.Show();
                SmoothScroll.Attach(list);
                window.UpdateLayout();
                var viewer = Descendant<ScrollViewer>(list)!;

                list.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
                var seen = new List<double>();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 1000)
                {
                    var frame = new DispatcherFrame();
                    Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
                    Dispatcher.PushFrame(frame);
                    if (seen.Count == 0 || seen[^1] != viewer.VerticalOffset) seen.Add(viewer.VerticalOffset);
                    Thread.Sleep(5);
                }
                window.Close();
                Assert.True(seen.Count > 5, $"{seen.Count} positions : le défilement saute");
                Assert.Equal(132, viewer.VerticalOffset, 0);
    }

    static T? Descendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child as T is { } match) return match;
            if (Descendant<T>(child) is { } deeper) return deeper;
        }
        return null;
    }
}
