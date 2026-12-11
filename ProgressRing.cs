using Android.Content;
using Android.Graphics;
using Android.Runtime;
using Android.Views;

namespace DndTimer;

/// <summary>A lightweight circular progress ring drawn on a canvas.</summary>
public sealed class ProgressRing : View
{
    readonly Paint _track = new(PaintFlags.AntiAlias);
    readonly Paint _progress = new(PaintFlags.AntiAlias);
    readonly RectF _bounds = new();
    float _fraction = 1f;

    public ProgressRing(Context context) : base(context) => Init();
    public ProgressRing(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) => Init();

    void Init()
    {
        foreach (var paint in new[] { _track, _progress })
        {
            paint.SetStyle(Paint.Style.Stroke);
            paint.StrokeCap = Paint.Cap.Round;
        }
    }

    public void SetStroke(float widthPx)
    {
        _track.StrokeWidth = widthPx;
        _progress.StrokeWidth = widthPx;
        Invalidate();
    }

    public void SetColors(Color track, Color progress)
    {
        _track.Color = track;
        _progress.Color = progress;
        Invalidate();
    }

    /// <summary>Filled portion of the ring, from 0 to 1, drawn clockwise from the top.</summary>
    public float Fraction
    {
        get => _fraction;
        set
        {
            var clamped = Math.Clamp(value, 0f, 1f);
            if (Math.Abs(clamped - _fraction) < 0.0005f) return;
            _fraction = clamped;
            Invalidate();
        }
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        var inset = _track.StrokeWidth / 2f + 1f;
        var size = Math.Min(Width, Height);
        var left = (Width - size) / 2f;
        var top = (Height - size) / 2f;
        _bounds.Set(left + inset, top + inset, left + size - inset, top + size - inset);
        canvas.DrawArc(_bounds, 0f, 360f, false, _track);
        if (_fraction > 0f) canvas.DrawArc(_bounds, -90f, 360f * _fraction, false, _progress);
    }
}
