using Android.App;
using Android.Graphics;
using Android.Views;
using Android.Widget;

namespace DndTimer;

/// <summary>
/// Spots a deliberate sideways swipe anywhere on a screen so the Timer and Schedules
/// screens can be switched by swiping as well as with the tabs at the top.
/// Swipes that start on controls that already move sideways (sliders, switches,
/// horizontal lists and wheels) are left to those controls.
/// </summary>
public sealed class SwipeNavigator
{
    readonly Action? _onSwipeLeft, _onSwipeRight;
    readonly float _minDistance;
    float _downX, _downY;
    long _downTime;
    bool _tracking;

    public SwipeNavigator(Activity activity, Action? onSwipeLeft, Action? onSwipeRight)
    {
        _onSwipeLeft = onSwipeLeft;
        _onSwipeRight = onSwipeRight;
        _minDistance = 90 * (activity.Resources?.DisplayMetrics?.Density ?? 1f);
    }

    /// <summary>
    /// Feed every touch event of the screen here. Returns true when the event finished
    /// a swipe; the caller should then cancel the touch for the views underneath.
    /// Positions are in window coordinates, as an activity receives them.
    /// </summary>
    public bool Handle(MotionEvent e, View? root)
    {
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                _downX = e.GetX(); _downY = e.GetY(); _downTime = e.EventTime;
                _tracking = root is null || !StartsOnSidewaysControl(root, (int)e.GetX(), (int)e.GetY());
                return false;
            case MotionEventActions.PointerDown:
            case MotionEventActions.Cancel:
                _tracking = false;
                return false;
            case MotionEventActions.Up:
                if (!_tracking) return false;
                _tracking = false;
                var dx = e.GetX() - _downX;
                var dy = e.GetY() - _downY;
                var elapsed = e.EventTime - _downTime;
                if (Math.Abs(dx) < _minDistance || Math.Abs(dx) < Math.Abs(dy) * 2 || elapsed > 900) return false;
                var action = dx < 0 ? _onSwipeLeft : _onSwipeRight;
                if (action is null) return false;
                action();
                return true;
            default:
                return false;
        }
    }

    static bool StartsOnSidewaysControl(View view, int x, int y)
    {
        if (!view.IsShown) return false;
        var bounds = new Rect();
        if (!view.GetGlobalVisibleRect(bounds) || !bounds.Contains(x, y)) return false;
        if (view is AbsSeekBar or HorizontalScrollView or CompoundButton or NumberPicker) return true;
        if (view is ViewGroup group)
            for (var index = 0; index < group.ChildCount; index++)
                if (group.GetChildAt(index) is { } child && StartsOnSidewaysControl(child, x, y)) return true;
        return false;
    }
}
