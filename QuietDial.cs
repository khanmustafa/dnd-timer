using Android.Content;
using Android.Graphics;
using Android.Runtime;
using Android.Views;

namespace DndTimer;

/// <summary>
/// Pixel-style circular dial. Drag around the ring to set minutes (one turn = 60 minutes,
/// keep turning for more, up to 24 hours). When not interactive it shows countdown progress.
/// </summary>
public sealed class QuietDial : View
{
    readonly Paint _track = new(PaintFlags.AntiAlias);
    readonly Paint _progress = new(PaintFlags.AntiAlias);
    readonly Paint _thumb = new(PaintFlags.AntiAlias);
    readonly Paint _thumbCenter = new(PaintFlags.AntiAlias);
    readonly Paint _tick = new(PaintFlags.AntiAlias);
    readonly RectF _bounds = new();
    float _fraction = 1f, _lastAngle;
    int _value = 30, _lap;
    bool _interactive = true;

    public int MinutesPerTurn { get; set; } = 60;
    public int Step { get; set; } = 5;
    public int MaxMinutes { get; set; } = 1440;
    public float MaxSizePx { get; set; } = float.MaxValue;
    public event Action<int>? ValueChanged;

    public QuietDial(Context context) : base(context) => Init();
    public QuietDial(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) => Init();

    void Init()
    {
        foreach (var paint in new[] { _track, _progress })
        {
            paint.SetStyle(Paint.Style.Stroke);
            paint.StrokeCap = Paint.Cap.Round;
        }
        _thumb.SetStyle(Paint.Style.Fill);
        _thumbCenter.SetStyle(Paint.Style.Fill);
        _tick.SetStyle(Paint.Style.Fill);
        Focusable = true;
    }

    public void SetStroke(float widthPx) { _track.StrokeWidth = widthPx; _progress.StrokeWidth = widthPx; Invalidate(); }

    public void SetColors(Color track, Color progress, Color thumbCenter, Color tick)
    {
        _track.Color = track; _progress.Color = progress; _thumb.Color = progress;
        _thumbCenter.Color = thumbCenter; _tick.Color = tick; Invalidate();
    }

    public bool Interactive { get => _interactive; set { _interactive = value; Invalidate(); } }

    /// <summary>Minutes selected on the dial.</summary>
    public int Value { get => _value; set => SetValue(value, notify: false); }

    /// <summary>Arc fill used when the dial is not interactive (0..1).</summary>
    public float Fraction
    {
        get => _fraction;
        set { var v = Math.Clamp(value, 0f, 1f); if (Math.Abs(v - _fraction) < .0005f) return; _fraction = v; Invalidate(); }
    }

    void SetValue(int minutes, bool notify)
    {
        minutes = Math.Clamp(minutes, 0, MaxMinutes);
        if (minutes == _value) return;
        _value = minutes; Invalidate();
        if (!notify) return;
        PerformHapticFeedback(FeedbackConstants.ClockTick);
        ValueChanged?.Invoke(minutes);
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var width = MeasureSpec.GetSize(widthMeasureSpec);
        var height = MeasureSpec.GetSize(heightMeasureSpec);
        var size = (int)Math.Min(Math.Min(width, height), MaxSizePx);
        SetMeasuredDimension(size, size);
    }

    float Radius => Math.Min(Width, Height) / 2f - _track.StrokeWidth;

    float LapFraction()
    {
        if (_value <= 0) return 0f;
        var inLap = _value % MinutesPerTurn;
        return inLap == 0 ? 1f : inLap / (float)MinutesPerTurn;
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        float cx = Width / 2f, cy = Height / 2f, r = Radius;
        _bounds.Set(cx - r, cy - r, cx + r, cy + r);
        canvas.DrawArc(_bounds, 0f, 360f, false, _track);

        // 12 tick dots inside the ring, like a clock face.
        var tickRadius = r - _track.StrokeWidth * 1.35f;
        for (var i = 0; i < 12; i++)
        {
            var a = Math.PI * 2 * i / 12;
            canvas.DrawCircle(cx + (float)Math.Sin(a) * tickRadius, cy - (float)Math.Cos(a) * tickRadius,
                i % 3 == 0 ? _track.StrokeWidth * .2f : _track.StrokeWidth * .12f, _tick);
        }

        var fraction = _interactive ? LapFraction() : _fraction;
        if (fraction > 0f) canvas.DrawArc(_bounds, -90f, 360f * fraction, false, _progress);
        if (!_interactive) return;

        var end = Math.PI * 2 * fraction;
        float tx = cx + (float)Math.Sin(end) * r, ty = cy - (float)Math.Cos(end) * r;
        canvas.DrawCircle(tx, ty, _track.StrokeWidth * .95f, _thumb);
        canvas.DrawCircle(tx, ty, _track.StrokeWidth * .35f, _thumbCenter);
    }

    float AngleOf(float x, float y)
    {
        var degrees = Math.Atan2(x - Width / 2f, Height / 2f - y) * 180 / Math.PI;
        return (float)((degrees + 360) % 360);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (!_interactive || !Enabled || e is null) return base.OnTouchEvent(e);
        var angle = AngleOf(e.GetX(), e.GetY());
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                Parent?.RequestDisallowInterceptTouchEvent(true);
                _lap = _value / MinutesPerTurn;
                if (_value > 0 && _value % MinutesPerTurn == 0) _lap--;
                _lastAngle = angle; Apply(angle); return true;
            case MotionEventActions.Move:
                if (_lastAngle > 270 && angle < 90) _lap++;
                else if (_lastAngle < 90 && angle > 270) _lap--;
                _lastAngle = angle; Apply(angle); return true;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                Parent?.RequestDisallowInterceptTouchEvent(false); return true;
        }
        return true;
    }

    void Apply(float angle)
    {
        if (_lap < 0) { _lap = 0; _lastAngle = 0; SetValue(Step, notify: true); return; }
        var inLap = (int)Math.Round(angle / 360f * MinutesPerTurn / Step) * Step;
        var raw = _lap * MinutesPerTurn + inLap;
        if (raw > MaxMinutes) { _lap = (MaxMinutes - 1) / MinutesPerTurn; _lastAngle = 359.9f; SetValue(MaxMinutes, notify: true); return; }
        SetValue(Math.Max(raw, Step), notify: true);
    }
}
