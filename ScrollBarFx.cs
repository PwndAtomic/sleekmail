using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace SleekMail;

/// <summary>Auto-hide behaviour for the overlay scrollbars: visible while scrolling or hovering, fades out afterwards.</summary>
public static class ScrollBarFx
{
    private static readonly ConditionalWeakTable<ScrollBar, object> LastPulse = new();

    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ScrollBar), RangeBase.ValueChangedEvent,
            new RoutedPropertyChangedEventHandler<double>((s, _) => { if (s is ScrollBar sb) Pulse(sb, 0.9, true); }));
        EventManager.RegisterClassHandler(typeof(ScrollBar), UIElement.MouseEnterEvent,
            new MouseEventHandler((s, _) => { if (s is ScrollBar sb) Hold(sb); }));
        EventManager.RegisterClassHandler(typeof(ScrollBar), UIElement.MouseLeaveEvent,
            new MouseEventHandler((s, _) => { if (s is ScrollBar sb) Pulse(sb, 0.5, false); }));
    }

    private static void Hold(ScrollBar sb)
    {
        sb.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(sb.Opacity, 1, TimeSpan.FromMilliseconds(110)) { FillBehavior = FillBehavior.HoldEnd });
    }

    private static void Pulse(ScrollBar sb, double hold, bool throttle)
    {
        if (!Experimental.On("app.autoHideScrollbars"))
        {
            sb.BeginAnimation(UIElement.OpacityProperty, null);
            sb.Opacity = 0.9;
            return;
        }
        if (sb.IsMouseOver || sb.Track?.Thumb?.IsDragging == true) return;
        if (throttle)
        {
            long now = Environment.TickCount64;
            if (LastPulse.TryGetValue(sb, out var last) && now - (long)last < 220 && sb.Opacity > 0.9) return;
            LastPulse.Remove(sb);
            LastPulse.Add(sb, now);
        }
        var ka = new DoubleAnimationUsingKeyFrames();
        ka.KeyFrames.Add(new LinearDoubleKeyFrame(sb.Opacity, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        ka.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
        ka.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(hold + 0.09))));
        ka.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(hold + 0.09 + 0.45))));
        sb.BeginAnimation(UIElement.OpacityProperty, ka);
    }
}
