using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using Google.Android.Material.Button;
using Google.Android.Material.TextField;
using Orientation = Android.Widget.Orientation;

namespace DndTimer;

[Activity(Label = "QuietMode", MainLauncher = true, Exported = true, Theme = "@style/AppTheme")]
public sealed class MainActivity : AppCompatActivity
{
    bool _darkTheme;
    Color PageColor => _darkTheme ? Color.Rgb(20, 19, 23) : Color.Rgb(248, 247, 252);
    Color CardColor => _darkTheme ? Color.Rgb(43, 41, 48) : Color.White;
    Color InkColor => _darkTheme ? Color.Rgb(242, 239, 247) : Color.Rgb(31, 31, 38);
    Color MutedColor => _darkTheme ? Color.Rgb(195, 190, 202) : Color.Rgb(101, 99, 112);
    Color PrimaryColor => _darkTheme ? Color.Rgb(207, 189, 255) : Color.Rgb(92, 75, 168);
    Color PrimarySoftColor => _darkTheme ? Color.Rgb(58, 49, 80) : Color.Rgb(235, 229, 255);
    Color ActiveColor => _darkTheme ? Color.Rgb(143, 220, 185) : Color.Rgb(44, 116, 91);
    Color ActiveSoftColor => _darkTheme ? Color.Rgb(28, 66, 52) : Color.Rgb(221, 245, 235);
    TextView _minutesLabel = null!, _durationHint = null!, _statusTitle = null!, _statusLabel = null!, _statusIcon = null!;
    LinearLayout _statusCard = null!;
    MaterialButton _startButton = null!, _stopButton = null!;
    MaterialButton _supportButton = null!;
    SupportManager? _supportManager;
    SwipeNavigator _swipe = null!;
    View? _content;
    readonly Handler _handler = new(Looper.MainLooper!);
    Action? _ticker;
    float _density;
    int Dp(int value) => (int)(value * _density);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _darkTheme = ThemeManager.IsDark(this);
        Delegate.SetLocalNightMode(_darkTheme ? AppCompatDelegate.ModeNightYes : AppCompatDelegate.ModeNightNo);
        _density = Resources?.DisplayMetrics?.Density ?? 1f;
        Window?.SetStatusBarColor(PageColor);
        Window?.SetNavigationBarColor(PageColor);
        if (!_darkTheme && Build.VERSION.SdkInt >= BuildVersionCodes.M)
            Window!.DecorView.SystemUiVisibility = (StatusBarVisibility)SystemUiFlags.LightStatusBar;

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(18), Dp(48), Dp(18), Dp(20));
        root.SetBackgroundColor(PageColor);

        var brandRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        brandRow.SetGravity(GravityFlags.CenterVertical);
        var brandIcon = new ImageView(this); brandIcon.SetImageResource(Resource.Mipmap.app_icon);
        brandRow.AddView(brandIcon, new LinearLayout.LayoutParams(Dp(40), Dp(40)));
        var brandText = new LinearLayout(this) { Orientation = Orientation.Vertical };
        brandText.SetPadding(Dp(11), 0, 0, 0);
        brandText.AddView(Label("QuietMode", 22, InkColor, true));
        brandText.AddView(Label("Quiet time, on your terms", 12, MutedColor));
        brandRow.AddView(brandText, new LinearLayout.LayoutParams(0, -2, 1));
        root.AddView(brandRow);

        var themeButton = new MaterialButton(this)
        {
            Text = _darkTheme ? "Appearance: Dark   ·   Switch to Light" : "Appearance: Light   ·   Switch to Dark",
            CornerRadius = Dp(14), InsetTop = 0, InsetBottom = 0, TextSize = 13,
            ContentDescription = _darkTheme ? "Dark appearance selected. Switch to light theme" : "Light appearance selected. Switch to dark theme"
        };
        themeButton.SetTextColor(PrimaryColor); themeButton.SetTypeface(null, TypefaceStyle.Bold);
        themeButton.BackgroundTintList = ColorStateList.ValueOf(PrimarySoftColor);
        themeButton.Click += (_, _) => { ThemeManager.SetDark(this, !_darkTheme); Recreate(); };
        root.AddView(themeButton, new LinearLayout.LayoutParams(-1, Dp(44)) { TopMargin = Dp(10) });

        var nav = new LinearLayout(this) { Orientation = Orientation.Horizontal }; nav.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6)); nav.Background = Rounded(CardColor, 28);
        var timerTab = NavButton("Timer", selected: true); timerTab.ContentDescription = "Timer, current screen";
        var schedulesTab = NavButton("Schedules", selected: false); schedulesTab.ContentDescription = "Open schedules"; schedulesTab.Click += (_, _) => OpenSchedules();
        nav.AddView(timerTab, new LinearLayout.LayoutParams(0, Dp(44), 1)); nav.AddView(schedulesTab, new LinearLayout.LayoutParams(0, Dp(44), 1));
        root.AddView(nav, new LinearLayout.LayoutParams(-1, Dp(56)) { TopMargin = Dp(10) });

        var modeCard = new LinearLayout(this) { Orientation = Orientation.Vertical }; modeCard.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12)); modeCard.Background = Rounded(CardColor, 20);
        modeCard.AddView(Label("What should QuietMode do?", 15, InkColor, true));
        modeCard.AddView(Label("Choose how your phone handles interruptions", 11, MutedColor));
        var selectedMode = QuietMode.DoNotDisturb;
        var modeRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        LinearLayout ModeOption(string title, string detail, out TextView heading)
        {
            var option = new LinearLayout(this) { Orientation = Orientation.Vertical, Clickable = true, Focusable = true };
            option.SetPadding(Dp(11), Dp(9), Dp(9), Dp(8)); heading = Label(title, 13, InkColor, true);
            option.AddView(heading); option.AddView(Label(detail, 11, MutedColor)); return option;
        }
        var dndOption = ModeOption("Do Not Disturb", "Block interruptions", out var dndTitle);
        var silentOption = ModeOption("Silent", "Vibrate, no ringtone", out var silentTitle);
        void RefreshMode()
        {
            var dndSelected = selectedMode == QuietMode.DoNotDisturb;
            dndOption.Background = Rounded(dndSelected ? PrimarySoftColor : PageColor, 17); silentOption.Background = Rounded(dndSelected ? PageColor : PrimarySoftColor, 17);
            dndTitle.Text = dndSelected ? "✓  Do Not Disturb" : "Do Not Disturb"; silentTitle.Text = dndSelected ? "Silent" : "✓  Silent";
            dndOption.ContentDescription = $"Do Not Disturb, {(dndSelected ? "selected" : "not selected")}. Blocks interruptions";
            silentOption.ContentDescription = $"Silent, {(!dndSelected ? "selected" : "not selected")}. Vibrates without ringing";
        }
        dndOption.Click += (_, _) => { selectedMode = QuietMode.DoNotDisturb; RefreshMode(); };
        silentOption.Click += (_, _) => { selectedMode = QuietMode.Silent; RefreshMode(); };
        modeRow.AddView(dndOption, new LinearLayout.LayoutParams(0, Dp(66), 1) { RightMargin = Dp(5) }); modeRow.AddView(silentOption, new LinearLayout.LayoutParams(0, Dp(66), 1) { LeftMargin = Dp(5) });
        modeCard.AddView(modeRow, new LinearLayout.LayoutParams(-1, Dp(72)) { TopMargin = Dp(7) }); RefreshMode();
        _statusCard = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _statusCard.SetGravity(GravityFlags.CenterVertical);
        _statusCard.SetPadding(Dp(15), Dp(12), Dp(15), Dp(12));
        _statusCard.Background = Rounded(CardColor, 22);
        root.AddView(_statusCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(14) });
        _statusIcon = Label("✓", 18, MutedColor, true);
        _statusIcon.Gravity = GravityFlags.Center;
        _statusIcon.Background = Rounded(_darkTheme ? Color.Rgb(55, 52, 61) : Color.Rgb(239, 238, 244), 16);
        _statusCard.AddView(_statusIcon, new LinearLayout.LayoutParams(Dp(38), Dp(38)));
        var statusText = new LinearLayout(this) { Orientation = Orientation.Vertical };
        statusText.SetPadding(Dp(14), 0, 0, 0);
        _statusTitle = Label("Ready when you are", 15, InkColor, true);
        _statusLabel = Label("No quiet session running", 12, MutedColor);
        statusText.AddView(_statusTitle);
        statusText.AddView(_statusLabel);
        _statusCard.AddView(statusText, new LinearLayout.LayoutParams(0, -2, 1));

        root.AddView(modeCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });

        var durationCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
        durationCard.SetPadding(Dp(18), Dp(16), Dp(18), Dp(16));
        durationCard.Background = Rounded(CardColor, 26);
        root.AddView(durationCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
        durationCard.AddView(Label("QUIET DURATION", 12, MutedColor, true));
        var durationValueRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        durationValueRow.SetGravity(GravityFlags.Center | GravityFlags.CenterVertical);
        _minutesLabel = Label("30m", 38, InkColor, true);
        _durationHint = Label("", 15, MutedColor);
        durationValueRow.AddView(_minutesLabel); durationValueRow.AddView(_durationHint);
        durationCard.AddView(durationValueRow, new LinearLayout.LayoutParams(-1, Dp(54)) { TopMargin = Dp(4) });

        var minutesInputLayout = new TextInputLayout(this)
        {
            Hint = "Type duration"
        };
        var minutesInput = new TextInputEditText(minutesInputLayout.Context)
        {
            Text = "30m",
            InputType = InputTypes.ClassText,
            Gravity = GravityFlags.Center,
            TextSize = 17
        };
        minutesInput.SetSingleLine(true);
        minutesInputLayout.AddView(minutesInput);
        var inputParams = new LinearLayout.LayoutParams(Dp(190), -2) { Gravity = GravityFlags.CenterHorizontal, TopMargin = Dp(6) };
        durationCard.AddView(minutesInputLayout, inputParams);

        var slider = new SeekBar(this) { Max = 1440, Progress = 30 };
        slider.ProgressTintList = ColorStateList.ValueOf(PrimaryColor);
        slider.ThumbTintList = ColorStateList.ValueOf(PrimaryColor);
        var durationExample = Label("Enter 1m–24h  ·  Example: 1h 30m", 11, MutedColor);
        durationExample.Gravity = GravityFlags.Center;
        durationCard.AddView(durationExample, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(4) });

        durationCard.AddView(Label("Quick picks", 13, InkColor, true), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
        var presetsScroll = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false };
        var presets = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var value in new[] { 15, 30, 45, 60, 90, 120 })
        {
            var text = value < 60 ? $"{value}m" : value == 60 ? "1h" : value == 90 ? "1h 30m" : "2h";
            var chip = Label(text, 14, PrimaryColor, true);
            chip.Gravity = GravityFlags.Center; chip.SetPadding(Dp(16), 0, Dp(16), 0);
            chip.Background = Rounded(PrimarySoftColor, 18); chip.Clickable = true;
            chip.Click += (_, _) => slider.Progress = value;
            presets.AddView(chip, new LinearLayout.LayoutParams(-2, Dp(36)) { RightMargin = Dp(9), TopMargin = Dp(6) });
        }
        presetsScroll.AddView(presets); durationCard.AddView(presetsScroll, new LinearLayout.LayoutParams(-1, Dp(46)));

        _startButton = new MaterialButton(this) { Text = "Start quiet time", TextSize = 16, CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0 };
        _startButton.SetTextColor(Color.White); _startButton.SetTypeface(null, TypefaceStyle.Bold);
        _startButton.BackgroundTintList = ColorStateList.ValueOf(PrimaryColor);
        _startButton.Click += (_, _) => StartTimer(slider.Progress, selectedMode);
        root.AddView(_startButton, new LinearLayout.LayoutParams(-1, Dp(52)) { TopMargin = Dp(12) });
        _stopButton = new MaterialButton(this) { Text = "Cancel quiet time", TextSize = 16, Visibility = ViewStates.Gone, CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0 };
        _stopButton.SetTextColor(_darkTheme ? Color.Rgb(255, 180, 180) : Color.Rgb(151, 48, 55)); _stopButton.SetTypeface(null, TypefaceStyle.Bold);
        _stopButton.BackgroundTintList = ColorStateList.ValueOf(_darkTheme ? Color.Rgb(83, 38, 42) : Color.Rgb(255, 232, 232));
        _stopButton.Click += (_, _) => { DndScheduler.Cancel(this, true); UpdateStatus(); };
        root.AddView(_stopButton, new LinearLayout.LayoutParams(-1, Dp(52)) { TopMargin = Dp(12) });

        var supportCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
        supportCard.SetPadding(Dp(15), Dp(13), Dp(15), Dp(13)); supportCard.Background = Rounded(CardColor, 20);
        supportCard.AddView(Label("Enjoying QuietMode?", 15, InkColor, true));
        supportCard.AddView(Label("Optional one-time support. Every feature stays available.", 12, MutedColor));
        _supportButton = new MaterialButton(this) { Text = "Checking Google Play price…", Enabled = false, CornerRadius = Dp(16), InsetTop = 0, InsetBottom = 0, TextSize = 14 };
        _supportButton.SetTypeface(null, TypefaceStyle.Bold); _supportButton.SetTextColor(PrimaryColor);
        _supportButton.BackgroundTintList = ColorStateList.ValueOf(PrimarySoftColor);
        supportCard.AddView(_supportButton, new LinearLayout.LayoutParams(-1, Dp(44)) { TopMargin = Dp(9) });
        root.AddView(supportCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });

        var footnote = Label("DND blocks interruptions. Silent switches the phone to vibrate without changing alarms. Your previous sound mode returns automatically.", 12, MutedColor);
        footnote.Gravity = GravityFlags.Center; footnote.SetPadding(Dp(10), Dp(10), Dp(10), 0); root.AddView(footnote);

        var scroll = new ScrollView(this)
        {
            FillViewport = true,
            VerticalScrollBarEnabled = true,
            ScrollBarStyle = ScrollbarStyles.InsideInset
        };
        scroll.AddView(root); SetContentView(scroll); _content = scroll;
        // Swipe left anywhere on the Timer screen to open Schedules.
        _swipe = new SwipeNavigator(this, onSwipeLeft: OpenSchedules, onSwipeRight: null);
        var syncingDuration = false;
        slider.ProgressChanged += (_, args) =>
        {
            _minutesLabel.Text = FormatTimerDuration(args.Progress);
            if (!syncingDuration) { syncingDuration = true; minutesInput.Text = DurationText.Format(args.Progress); minutesInput.SetSelection(minutesInput.Text?.Length ?? 0); syncingDuration = false; }
            _startButton.Enabled = args.Progress > 0; _startButton.Alpha = args.Progress > 0 ? 1f : .45f;
        };
        minutesInput.TextChanged += (_, _) =>
        {
            if (syncingDuration) return;
            if (!DurationText.TryParse(minutesInput.Text, out var typed) || typed is < 1 or > 1440)
            {
                minutesInputLayout.Error = string.IsNullOrWhiteSpace(minutesInput.Text) ? null : "Enter up to 24h";
                _startButton.Enabled = false; _startButton.Alpha = .45f; return;
            }
            minutesInputLayout.Error = null;
            syncingDuration = true; slider.Progress = Math.Clamp(typed, 0, 1440); syncingDuration = false;
            _minutesLabel.Text = FormatTimerDuration(slider.Progress);
            _startButton.Enabled = slider.Progress > 0; _startButton.Alpha = slider.Progress > 0 ? 1f : .45f;
        };
        minutesInput.FocusChange += (_, args) =>
        {
            if (!args.HasFocus) minutesInput.Text = DurationText.Format(slider.Progress);
        };
        _ticker = () => { UpdateStatus(); _handler.PostDelayed(_ticker!, 1000); };
        _supportManager = new SupportManager(this, (message, enabled) => { _supportButton.Text = message; _supportButton.Enabled = enabled; _supportButton.Alpha = enabled ? 1f : .72f; });
        _supportButton.Click += (_, _) => _supportManager.LaunchPurchase();
        _ = _supportManager.InitializeAsync();
    }

    TextView Label(string text, float size, Color color, bool bold = false)
    {
        var view = new TextView(this) { Text = text, TextSize = size }; view.SetTextColor(color);
        if (bold) view.SetTypeface(null, TypefaceStyle.Bold); return view;
    }

    static string FormatTimerDuration(int totalMinutes) => DurationText.Format(totalMinutes);

    GradientDrawable Rounded(Color color, int radius)
    {
        var drawable = new GradientDrawable(); drawable.SetColor(color); drawable.SetCornerRadius(Dp(radius)); return drawable;
    }

    MaterialButton NavButton(string text, bool selected)
    {
        var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0, TextSize = 14 };
        button.SetTypeface(null, TypefaceStyle.Bold); button.SetTextColor(selected ? (_darkTheme ? Color.Rgb(35, 29, 48) : Color.White) : MutedColor);
        button.BackgroundTintList = ColorStateList.ValueOf(selected ? PrimaryColor : Color.Transparent); return button;
    }

    void OpenSchedules()
    {
        var intent = new Intent(this, typeof(ScheduleActivity));
        intent.AddFlags(ActivityFlags.ReorderToFront);
        StartActivity(intent);
#pragma warning disable CA1422 // Still supported on Android 14+; keeps one code path for every version.
        OverridePendingTransition(Resource.Animation.slide_in_right, Resource.Animation.slide_out_left);
#pragma warning restore CA1422
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e is not null && _swipe is not null && _swipe.Handle(e, _content))
        {
            // The swipe opened another screen, so cancel the touch for whatever was under the finger.
            var cancel = MotionEvent.Obtain(e)!;
            cancel.Action = MotionEventActions.Cancel;
            base.DispatchTouchEvent(cancel);
            cancel.Recycle();
            return true;
        }
        return base.DispatchTouchEvent(e);
    }

    protected override void OnResume() { base.OnResume(); _handler.RemoveCallbacks(_ticker!); _handler.Post(_ticker!); }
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
        _startButton.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        _stopButton.Visibility = active ? ViewStates.Visible : ViewStates.Gone;
        if (!active)
        {
            _statusTitle.Text = "Ready when you are"; _statusLabel.Text = "No quiet session running"; _statusIcon.Text = "✓";
            _statusIcon.SetTextColor(MutedColor); _statusIcon.Background = Rounded(_darkTheme ? Color.Rgb(55, 52, 61) : Color.Rgb(239, 238, 244), 16);
            _statusCard.Background = Rounded(CardColor, 22); return;
        }
        var span = TimeSpan.FromMilliseconds(remaining);
        var clock = span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:D2}:{span.Seconds:D2}" : $"{span.Minutes:D2}:{span.Seconds:D2}";
        var modeName = DndScheduler.GetActiveMode(this) == QuietMode.Silent ? "Silent" : "Do Not Disturb";
        _statusTitle.Text = $"{modeName} is active"; _statusLabel.Text = $"{clock} remaining"; _statusIcon.Text = "☾";
        _statusIcon.SetTextColor(ActiveColor); _statusIcon.Background = Rounded(CardColor, 16); _statusCard.Background = Rounded(ActiveSoftColor, 22);
    }
}
