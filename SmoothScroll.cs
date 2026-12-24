using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

/// <summary>Frame-synchronised, eased mouse-wheel scrolling (ListBox, TreeView, plain ScrollViewers).</summary>
public static class SmoothScroll
{
    private sealed class State
    {
        public double Target, Cur;
        public bool Running;
        public DateTime Last;
        public ScrollViewer? Sv;
    }

    private static readonly ConditionalWeakTable<DependencyObject, object> Attached = new();

    private static ScrollViewer? Find(DependencyObject d)
    {
        if (d is ScrollViewer sv) return sv;
        int n = VisualTreeHelper.GetChildrenCount(d);
        for (int i = 0; i < n; i++)
        {
            var r = Find(VisualTreeHelper.GetChild(d, i));
            if (r != null) return r;
        }
        return null;
    }

    private static ScrollViewer? NearestViewer(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is ScrollViewer sv) return sv;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    /// <summary>Explicit hook for a list control that uses pixel-based virtualisation.</summary>
    public static void Attach(Control host, double speed = 1.0) => Hook(host, () => Find(host), speed, false);

    /// <summary>Hooks every plain (non item-virtualised) ScrollViewer automatically; called from a class handler.</summary>
    public static void AttachAuto(ScrollViewer sv)
    {
        if (sv.CanContentScroll || sv.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled) return;
        if (Attached.TryGetValue(sv, out _)) return;
        Attached.Add(sv, true);
        Hook(sv, () => sv, 1.0, true);
    }

    private static void Hook(UIElement host, Func<ScrollViewer?> find, double speed, bool onlyNearest)
    {
        var st = new State();

        void Stop()
        {
            if (!st.Running) return;
            st.Running = false;
            CompositionTarget.Rendering -= Tick;
        }

        void Tick(object? s, EventArgs a)
        {
            var sv = st.Sv;
            if (sv == null) { Stop(); return; }
            var now = DateTime.UtcNow;
            double dt = Math.Min(0.05, (now - st.Last).TotalSeconds);
            st.Last = now;
            st.Target = Math.Clamp(st.Target, 0, sv.ScrollableHeight);
            st.Cur += (st.Target - st.Cur) * (1 - Math.Exp(-dt * Math.Clamp(Db.Settings.ScrollSmooth, 4, 40)));
            if (Math.Abs(st.Target - st.Cur) < 0.35) { st.Cur = st.Target; sv.ScrollToVerticalOffset(st.Cur); Stop(); return; }
            sv.ScrollToVerticalOffset(st.Cur);
        }

        host.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || !Experimental.On("app.smoothScroll")) return;
            st.Sv ??= find();
            var sv = st.Sv;
            if (sv == null || sv.ScrollableHeight <= 0) return;
            // a nested scroll viewer under the mouse (e.g. a list inside a settings page) handles its own wheel
            if (onlyNearest && NearestViewer(e.OriginalSource as DependencyObject) != sv) return;
            e.Handled = true;
            if (!st.Running) st.Cur = st.Target = sv.VerticalOffset;
            st.Target = Math.Clamp(st.Target - e.Delta * 1.25 * speed * Math.Clamp(Db.Settings.ScrollSpeed, 0.2, 4), 0, sv.ScrollableHeight);
            if (!st.Running)
            {
                st.Running = true;
                st.Last = DateTime.UtcNow;
                CompositionTarget.Rendering += Tick;
            }
        };
    }
}
