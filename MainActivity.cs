using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using Google.Android.Material.Button;
using Google.Android.Material.TextField;

namespace DndTimer;

[Activity(Label = "QuietMode", MainLauncher = true, Exported = true, Theme = "@style/AppTheme",
    LaunchMode = LaunchMode.SingleTop)]
public sealed class MainActivity : AppCompatActivity
{
    Palette P = null!;
    UiKit K = null!;
    QuietDial _dial = null!;
    TextView _headline = null!, _value = null!, _caption = null!, _hint = null!, _next = null!;
    View _modeToggle = null!;
    LinearLayout _chipsRow = null!, _activeActions = null!;
    MaterialButton _start = null!;
    readonly List<(TextView Chip, int Minutes)> _chips = [];
    QuietMode _mode = QuietMode.DoNotDisturb;
    string _supportMessage = "Checking Google Play…";
    bool _supportReady;
    SupportManager? _supportManager;
    readonly Handler _handler = new(Looper.MainLooper!);
    Action? _ticker;
    SwipeNavigator? _swipe;
    View? _root;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var dark = ThemeManager.IsDark(this);
        Delegate.SetLocalNightMode(dark ? AppCompatDelegate.ModeNightYes : AppCompatDelegate.ModeNightNo);
        P = Palette.For(this, dark); K = new UiKit(this, P); K.EdgeToEdge(Window!);

        var root = K.Column(); root.SetBackgroundColor(P.Surface);
        UiKit.PadTopForStatusBar(root, K.Dp(4));

        // Top app bar
        var bar = K.Row(); bar.SetPadding(K.Dp(20), 0, K.Dp(8), 0);
        bar.AddView(K.Text("QuietMode", 24, P.OnSurface), new LinearLayout.LayoutParams(0, -2, 1));
        var support = K.IconButton(Resource.Drawable.ic_heart, P.OnSurfaceVariant, "Support QuietMode");
        support.Click += (_, _) =>
        {
            if (_supportReady) _supportManager?.LaunchPurchase();
            else Toast.MakeText(this, _supportMessage, ToastLength.Short)?.Show();
        };
        bar.AddView(support, new LinearLayout.LayoutParams(K.Dp(48), K.Dp(48)));
        var theme = K.IconButton(dark ? Resource.Drawable.ic_light_mode : Resource.Drawable.ic_dark_mode, P.OnSurfaceVariant,
            dark ? "Switch to light theme" : "Switch to dark theme");
        theme.Click += (_, _) => { ThemeManager.SetDark(this, !dark); Recreate(); };
        bar.AddView(theme, new LinearLayout.LayoutParams(K.Dp(48), K.Dp(48)));
        root.AddView(bar, new LinearLayout.LayoutParams(-1, K.Dp(64)));

        // Mode
        _modeToggle = K.Segmented([("Do Not Disturb", Resource.Drawable.ic_dnd), ("Silent", Resource.Drawable.ic_vibration)], 0,
            index => { _mode = index == 0 ? QuietMode.DoNotDisturb : QuietMode.Silent; UpdateStatus(); }, out _);
        root.AddView(_modeToggle, new LinearLayout.LayoutParams(-1, K.Dp(48)) { LeftMargin = K.Dp(20), RightMargin = K.Dp(20), TopMargin = K.Dp(4) });

        // Dial with centred readout; fills the remaining height so nothing scrolls.
        var dialFrame = new FrameLayout(this);
        _dial = new QuietDial(this) { MaxSizePx = K.Dp(360), ContentDescription = "Duration dial" };
        _dial.SetStroke(K.Dp(14));
        dialFrame.AddView(_dial, new FrameLayout.LayoutParams(-1, -1) { Gravity = GravityFlags.Center });
        var center = K.Column(); center.SetGravity(GravityFlags.Center); center.Clickable = true; center.Focusable = true;
        center.SetPadding(K.Dp(12), K.Dp(12), K.Dp(12), K.Dp(12));
        _headline = K.Text("", 14, P.OnSurfaceVariant, UiKit.Medium); _headline.Gravity = GravityFlags.Center;
        _value = K.Text("30m", 52, P.OnSurface); _value.Gravity = GravityFlags.Center; _value.SetSingleLine(true);
        _caption = K.Text("", 15, P.OnSurfaceVariant); _caption.Gravity = GravityFlags.Center;
        _hint = K.Text("Tap to type", 12, P.Primary, UiKit.Medium); _hint.Gravity = GravityFlags.Center;
        // Each line sizes to its own text and is centred; sharing one width cut the text off.
        LinearLayout.LayoutParams Line(int topMargin = 0) => new(-2, -2) { Gravity = GravityFlags.CenterHorizontal, TopMargin = topMargin };
        center.AddView(_headline, Line()); center.AddView(_value, Line()); center.AddView(_caption, Line());
        center.AddView(_hint, Line(K.Dp(6)));
        center.Click += (_, _) => { if (DndScheduler.GetRemainingMilliseconds(this) <= 0) ShowTypeDialog(); };
        dialFrame.AddView(center, new FrameLayout.LayoutParams(-2, -2) { Gravity = GravityFlags.Center });
        root.AddView(dialFrame, new LinearLayout.LayoutParams(-1, 0, 1) { LeftMargin = K.Dp(28), RightMargin = K.Dp(28), TopMargin = K.Dp(12), BottomMargin = K.Dp(8) });

        // Quick picks
        _chipsRow = K.Row(); _chipsRow.SetGravity(GravityFlags.Center);
        foreach (var minutes in new[] { 15, 30, 60, 120 })
        {
            var chip = K.Chip(DurationText.Format(minutes));
            chip.ContentDescription = $"Set duration to {DurationText.Format(minutes)}";
            chip.Click += (_, _) => { _dial.Value = minutes; OnDurationChanged(); };
            _chips.Add((chip, minutes));
            _chipsRow.AddView(chip, new LinearLayout.LayoutParams(-2, K.Dp(36)) { LeftMargin = K.Dp(4), RightMargin = K.Dp(4) });
        }
        root.AddView(_chipsRow, new LinearLayout.LayoutParams(-1, -2));

        // Next schedule
        _next = K.Text("", 13, P.OnSurfaceVariant, UiKit.Medium); _next.Gravity = GravityFlags.Center;
        _next.SetPadding(K.Dp(14), K.Dp(8), K.Dp(16), K.Dp(8)); _next.Clickable = true; _next.Focusable = true;
        K.StartIcon(_next, Resource.Drawable.ic_schedule, P.OnSurfaceVariant, 16);
        _next.Click += (_, _) => OpenSchedules();
        root.AddView(_next, new LinearLayout.LayoutParams(-2, -2) { Gravity = GravityFlags.CenterHorizontal, TopMargin = K.Dp(10) });

        // Actions
        _start = K.Filled("Start");
        _start.Click += (_, _) => StartTimer(_dial.Value, _mode);
        root.AddView(_start, new LinearLayout.LayoutParams(-1, K.Dp(64)) { LeftMargin = K.Dp(20), RightMargin = K.Dp(20), TopMargin = K.Dp(14), BottomMargin = K.Dp(16) });
        _activeActions = K.Row(); _activeActions.Visibility = ViewStates.Gone;
        var extend = K.Tonal("+15 min", Resource.Drawable.ic_add);
        extend.Click += (_, _) => ExtendSession(15);
        var end = K.Button("End now", P.ErrorContainer, P.OnErrorContainer);
        end.Click += (_, _) => { DndScheduler.Cancel(this, true); UpdateStatus(); };
        _activeActions.AddView(extend, new LinearLayout.LayoutParams(0, K.Dp(64), 1) { RightMargin = K.Dp(6) });
        _activeActions.AddView(end, new LinearLayout.LayoutParams(0, K.Dp(64), 1) { LeftMargin = K.Dp(6) });
        root.AddView(_activeActions, new LinearLayout.LayoutParams(-1, K.Dp(64)) { LeftMargin = K.Dp(20), RightMargin = K.Dp(20), TopMargin = K.Dp(14), BottomMargin = K.Dp(16) });

        root.AddView(K.BottomNav(UiKit.NavTimer, id => { if (id == UiKit.NavSchedules) OpenSchedules(); }), new LinearLayout.LayoutParams(-1, -2));
        SetContentView(root);
        _root = root;
        // Swipe left anywhere (except on the dial while it can be dragged) to open Schedules.
        _swipe = new SwipeNavigator(this, onSwipeLeft: () => OpenSchedules(slide: true), onSwipeRight: null);

        _dial.ValueChanged += _ => OnDurationChanged();
        OnDurationChanged();
        _ticker = () => { UpdateStatus(); _handler.PostDelayed(_ticker!, 1000); };
        _supportManager = new SupportManager(this, (message, enabled) => { _supportMessage = message; _supportReady = enabled; });
        _ = _supportManager.InitializeAsync();
    }

    void OpenSchedules(bool slide = false)
    {
        var intent = new Intent(this, typeof(ScheduleActivity));
        if (!slide) intent.AddFlags(ActivityFlags.NoAnimation);
        StartActivity(intent);
        if (!slide) return;
#pragma warning disable CA1422
        OverridePendingTransition(Resource.Animation.slide_in_right, Resource.Animation.slide_out_left);
#pragma warning restore CA1422
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e is not null && _swipe is not null && _swipe.Handle(e, _root))
        {
            // The swipe is used up here, so tell the views underneath their touch ended.
            var cancel = MotionEvent.Obtain(e)!;
            cancel.Action = MotionEventActions.Cancel;
            base.DispatchTouchEvent(cancel);
            cancel.Recycle();
            return true;
        }
        return base.DispatchTouchEvent(e);
    }

    void OnDurationChanged()
    {
        foreach (var (chip, minutes) in _chips) K.SetChip(chip, _dial.Value == minutes);
        _start.Enabled = _dial.Value > 0; _start.Alpha = _dial.Value > 0 ? 1f : .5f;
        UpdateStatus();
    }

    void ShowTypeDialog()
    {
        var layout = new TextInputLayout(this) { Hint = "Duration, e.g. 1h 30m" };
        layout.SetPadding(K.Dp(20), K.Dp(8), K.Dp(20), 0);
        var input = new TextInputEditText(layout.Context) { Text = DurationText.Format(_dial.Value), InputType = InputTypes.ClassText };
        input.SetSingleLine(true); input.SetSelectAllOnFocus(true); layout.AddView(input);
        new AndroidX.AppCompat.App.AlertDialog.Builder(this)
            .SetTitle("Set duration")
            .SetView(layout)
            .SetNegativeButton("Cancel", (_, _) => { })
            .SetPositiveButton("Set", (_, _) =>
            {
                if (DurationText.TryParse(input.Text, out var minutes) && minutes is >= 1 and <= 1440) { _dial.Value = minutes; OnDurationChanged(); }
                else Toast.MakeText(this, "Enter 1m to 24h, for example 1h 30m", ToastLength.Long)?.Show();
            })
            .Show();
        input.RequestFocus();
    }

    void ExtendSession(int minutes)
    {
        var remaining = DndScheduler.GetRemainingMilliseconds(this);
        if (remaining <= 0) return;
        var total = Math.Min(1440, (int)Math.Ceiling(remaining / 60000.0) + minutes);
        DndScheduler.Start(this, total, mode: DndScheduler.GetActiveMode(this));
        UpdateStatus();
    }

    void RefreshNextSchedule()
    {
        var pausedUntil = ScheduleManager.GetPausedUntil(this);
        var next = ScheduleManager.Load(this).Where(x => x.Enabled)
            .Select(x => (Schedule: x, At: ScheduleManager.GetNextOccurrence(x, pausedUntil)))
            .OrderBy(x => x.At).FirstOrDefault();
        if (next.Schedule is null) _next.Text = "No schedules · Set one up";
        else if (pausedUntil is DateTime until) _next.Text = $"Schedules paused until {until:ddd d MMM}";
        else _next.Text = $"Next: {next.Schedule.Title} · {FormatWhen(next.At)}";
    }

    static string FormatWhen(DateTime at)
    {
        if (at.Date == DateTime.Today) return $"today {at:h:mm tt}";
        if (at.Date == DateTime.Today.AddDays(1)) return $"tomorrow {at:h:mm tt}";
        return $"{at:ddd} {at:h:mm tt}";
    }

    static string FormatEnd(DateTime end) =>
        end.Date == DateTime.Today ? $"{end:h:mm tt}" : end.Date == DateTime.Today.AddDays(1) ? $"{end:h:mm tt} tomorrow" : $"{end:ddd h:mm tt}";

    protected override void OnResume() { base.OnResume(); RefreshNextSchedule(); _handler.RemoveCallbacks(_ticker!); _handler.Post(_ticker!); }
    protected override void OnPause() { _handler.RemoveCallbacks(_ticker!); base.OnPause(); }
    protected override void OnDestroy() { _supportManager?.Dispose(); base.OnDestroy(); }

    void StartTimer(int minutes, QuietMode mode)
    {
        if (minutes <= 0) return;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu && CheckSelfPermission(Android.Manifest.Permission.PostNotifications) != Permission.Granted)
        {
            RequestPermissions([Android.Manifest.Permission.PostNotifications], 2001);
            Toast.MakeText(this, "Allow notifications, then tap Start again.", ToastLength.Long)?.Show(); return;
        }
        var notificationManager = (NotificationManager)GetSystemService(NotificationService)!;
        if (!notificationManager.IsNotificationPolicyAccessGranted)
        {
            Toast.MakeText(this, "Allow sound mode control, then tap Start again.", ToastLength.Long)?.Show();
            StartActivity(new Intent(Settings.ActionNotificationPolicyAccessSettings)); return;
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.S && !((AlarmManager)GetSystemService(AlarmService)!).CanScheduleExactAlarms())
        {
            try
            {
                var intent = new Intent(Settings.ActionRequestScheduleExactAlarm);
                intent.SetData(Android.Net.Uri.Parse($"package:{PackageName}")); StartActivity(intent);
                Toast.MakeText(this, "Allow exact alarms, then tap Start again.", ToastLength.Long)?.Show(); return;
            }
            catch (ActivityNotFoundException) { }
        }
        if (!DndScheduler.Start(this, minutes, mode: mode))
            Toast.MakeText(this, "Could not change the phone's sound mode. Check sound mode control access.", ToastLength.Long)?.Show();
        UpdateStatus();
    }

    void UpdateStatus()
    {
        var remaining = DndScheduler.GetRemainingMilliseconds(this); var active = remaining > 0;
        _modeToggle.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        _chipsRow.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        _start.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        _activeActions.Visibility = active ? ViewStates.Visible : ViewStates.Gone;
        _hint.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        if (!active)
        {
            _dial.Interactive = true;
            _dial.SetColors(P.SurfaceContainerHigh, P.Primary, P.OnPrimary, P.OutlineVariant);
            _headline.Text = _mode == QuietMode.Silent ? "Silent for" : "Do Not Disturb for";
            _headline.SetTextColor(P.OnSurfaceVariant);
            _value.Text = DurationText.Format(_dial.Value);
            _caption.Text = _dial.Value > 0 ? $"until {FormatEnd(DateTime.Now.AddMinutes(_dial.Value))}" : "Drag the dial";
            return;
        }
        var span = TimeSpan.FromMilliseconds(remaining);
        var clock = span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:D2}:{span.Seconds:D2}" : $"{span.Minutes:D2}:{span.Seconds:D2}";
        var total = Math.Max(remaining, DndScheduler.GetSessionLengthMilliseconds(this));
        var end = DateTimeOffset.FromUnixTimeMilliseconds(DndScheduler.GetEndUnixMilliseconds(this)).LocalDateTime;
        _dial.Interactive = false;
        _dial.SetColors(P.SurfaceContainerHigh, P.Primary, P.OnPrimary, P.OutlineVariant);
        _dial.Fraction = total > 0 ? (float)remaining / total : 0f;
        _headline.Text = DndScheduler.GetActiveMode(this) == QuietMode.Silent ? "Silent on" : "Do Not Disturb on";
        _headline.SetTextColor(P.Primary);
        _value.Text = clock;
        _caption.Text = $"until {FormatEnd(end)}\n{DndScheduler.GetActiveTitle(this)}";
    }
}
