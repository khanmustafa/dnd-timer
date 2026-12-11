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
    Color OnPrimaryColor => _darkTheme ? Color.Rgb(35, 29, 48) : Color.White;
    Color PrimarySoftColor => _darkTheme ? Color.Rgb(58, 49, 80) : Color.Rgb(235, 229, 255);
    Color ActiveColor => _darkTheme ? Color.Rgb(143, 220, 185) : Color.Rgb(44, 116, 91);
    Color ActiveSoftColor => _darkTheme ? Color.Rgb(28, 66, 52) : Color.Rgb(221, 245, 235);
    Color OutlineColor => _darkTheme ? Color.Rgb(73, 69, 79) : Color.Rgb(231, 228, 238);
    TextView _minutesLabel = null!, _ringCaption = null!, _statusTitle = null!, _statusPill = null!;
    TextView _nextScheduleLabel = null!;
    ProgressRing _ring = null!;
    SeekBar _slider = null!;
    LinearLayout _setupGroup = null!;
    readonly List<(TextView Chip, int Minutes)> _presetChips = [];
    MaterialButton _startButton = null!, _stopButton = null!;
    MaterialButton _supportButton = null!;
    SupportManager? _supportManager;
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
        root.SetPadding(Dp(18), Dp(44), Dp(18), Dp(24));
        root.SetBackgroundColor(PageColor);

        // Header: brand on the left, compact appearance toggle on the right.
        var brandRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        brandRow.SetGravity(GravityFlags.CenterVertical);
        var brandIcon = new ImageView(this); brandIcon.SetImageResource(Resource.Mipmap.app_icon);
        brandRow.AddView(brandIcon, new LinearLayout.LayoutParams(Dp(42), Dp(42)));
        var brandText = new LinearLayout(this) { Orientation = Orientation.Vertical };
        brandText.SetPadding(Dp(12), 0, 0, 0);
        brandText.AddView(Label("QuietMode", 22, InkColor, true));
        brandText.AddView(Label("Quiet time, on your terms", 12, MutedColor));
        brandRow.AddView(brandText, new LinearLayout.LayoutParams(0, -2, 1));
        var themeButton = new MaterialButton(this)
        {
            Text = _darkTheme ? "☀" : "☾", TextSize = 18, CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0,
            ContentDescription = _darkTheme ? "Dark appearance. Switch to light" : "Light appearance. Switch to dark"
        };
        themeButton.SetMinWidth(0); themeButton.SetMinimumWidth(0); themeButton.SetPadding(0, 0, 0, 0);
        themeButton.SetTextColor(PrimaryColor);
        themeButton.BackgroundTintList = ColorStateList.ValueOf(PrimarySoftColor);
        themeButton.Click += (_, _) => { ThemeManager.SetDark(this, !_darkTheme); Recreate(); };
        brandRow.AddView(themeButton, new LinearLayout.LayoutParams(Dp(44), Dp(44)));
        root.AddView(brandRow);

        var nav = new LinearLayout(this) { Orientation = Orientation.Horizontal }; nav.SetPadding(Dp(5), Dp(5), Dp(5), Dp(5)); nav.Background = Rounded(CardColor, 28);
        var timerTab = NavButton("Timer", selected: true); timerTab.ContentDescription = "Timer, current screen";
        var schedulesTab = NavButton("Schedules", selected: false); schedulesTab.ContentDescription = "Open schedules"; schedulesTab.Click += (_, _) => StartActivity(new Intent(this, typeof(ScheduleActivity)));
        nav.AddView(timerTab, new LinearLayout.LayoutParams(0, Dp(44), 1)); nav.AddView(schedulesTab, new LinearLayout.LayoutParams(0, Dp(44), 1));
        root.AddView(nav, new LinearLayout.LayoutParams(-1, Dp(54)) { TopMargin = Dp(16) });

        // Hero: live status pill, progress ring with the countdown or chosen duration.
        var hero = new LinearLayout(this) { Orientation = Orientation.Vertical };
        hero.SetGravity(GravityFlags.CenterHorizontal);
        hero.SetPadding(Dp(16), Dp(16), Dp(16), Dp(18)); hero.Background = Rounded(CardColor, 28);
        _statusPill = Label("", 12, MutedColor, true); _statusPill.SetPadding(Dp(12), Dp(5), Dp(12), Dp(5));
        hero.AddView(_statusPill, new LinearLayout.LayoutParams(-2, -2));
        var ringFrame = new FrameLayout(this);
        _ring = new ProgressRing(this); _ring.SetStroke(Dp(12));
        ringFrame.AddView(_ring, new FrameLayout.LayoutParams(-1, -1));
        var ringCenter = new LinearLayout(this) { Orientation = Orientation.Vertical };
        ringCenter.SetGravity(GravityFlags.Center);
        _minutesLabel = Label("30m", 40, InkColor, true); _minutesLabel.Gravity = GravityFlags.Center;
        _ringCaption = Label("", 13, MutedColor); _ringCaption.Gravity = GravityFlags.Center;
        ringCenter.AddView(_minutesLabel); ringCenter.AddView(_ringCaption);
        ringFrame.AddView(ringCenter, new FrameLayout.LayoutParams(-1, -1) { Gravity = GravityFlags.Center });
        hero.AddView(ringFrame, new LinearLayout.LayoutParams(Dp(224), Dp(224)) { TopMargin = Dp(12) });
        _statusTitle = Label("", 15, InkColor, true); _statusTitle.Gravity = GravityFlags.Center;
        hero.AddView(_statusTitle, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });
        root.AddView(hero, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(14) });

        // Everything used to set up a session; hidden while one is running.
        _setupGroup = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(_setupGroup, new LinearLayout.LayoutParams(-1, -2));

        var modeCard = new LinearLayout(this) { Orientation = Orientation.Vertical }; modeCard.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14)); modeCard.Background = Rounded(CardColor, 24);
        modeCard.AddView(Label("Mode", 15, InkColor, true));
        modeCard.AddView(Label("How your phone handles interruptions", 12, MutedColor));
        var selectedMode = QuietMode.DoNotDisturb;
        var modeRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        LinearLayout ModeOption(string icon, string title, string detail, out TextView heading)
        {
            var option = new LinearLayout(this) { Orientation = Orientation.Vertical, Clickable = true, Focusable = true };
            option.SetPadding(Dp(12), Dp(10), Dp(10), Dp(10));
            option.AddView(Label(icon, 18, InkColor));
            heading = Label(title, 14, InkColor, true);
            option.AddView(heading); option.AddView(Label(detail, 11, MutedColor)); return option;
        }
        var dndOption = ModeOption("🌙", "Do Not Disturb", "Block interruptions", out var dndTitle);
        var silentOption = ModeOption("📳", "Silent", "Vibrate, no ringtone", out var silentTitle);
        void RefreshMode()
        {
            var dndSelected = selectedMode == QuietMode.DoNotDisturb;
            dndOption.Background = Outlined(dndSelected ? PrimarySoftColor : PageColor, dndSelected ? PrimaryColor : OutlineColor, 18);
            silentOption.Background = Outlined(dndSelected ? PageColor : PrimarySoftColor, dndSelected ? OutlineColor : PrimaryColor, 18);
            dndTitle.SetTextColor(dndSelected ? PrimaryColor : InkColor); silentTitle.SetTextColor(dndSelected ? InkColor : PrimaryColor);
            dndOption.ContentDescription = $"Do Not Disturb, {(dndSelected ? "selected" : "not selected")}. Blocks interruptions";
            silentOption.ContentDescription = $"Silent, {(!dndSelected ? "selected" : "not selected")}. Vibrates without ringing";
        }
        dndOption.Click += (_, _) => { selectedMode = QuietMode.DoNotDisturb; RefreshMode(); };
        silentOption.Click += (_, _) => { selectedMode = QuietMode.Silent; RefreshMode(); };
        modeRow.AddView(dndOption, new LinearLayout.LayoutParams(0, -2, 1) { RightMargin = Dp(5) }); modeRow.AddView(silentOption, new LinearLayout.LayoutParams(0, -2, 1) { LeftMargin = Dp(5) });
        modeCard.AddView(modeRow, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) }); RefreshMode();
        _setupGroup.AddView(modeCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });

        var durationCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
        durationCard.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14));
        durationCard.Background = Rounded(CardColor, 24);
        _setupGroup.AddView(durationCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });
        var durationHeader = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        durationHeader.SetGravity(GravityFlags.CenterVertical);
        var durationTitles = new LinearLayout(this) { Orientation = Orientation.Vertical };
        durationTitles.AddView(Label("Duration", 15, InkColor, true));
        durationTitles.AddView(Label("1m to 24h, e.g. 1h 30m", 12, MutedColor));
        durationHeader.AddView(durationTitles, new LinearLayout.LayoutParams(0, -2, 1));

        var minutesInputLayout = new TextInputLayout(this) { Hint = "Duration" };
        var minutesInput = new TextInputEditText(minutesInputLayout.Context)
        {
            Text = "30m",
            InputType = InputTypes.ClassText,
            Gravity = GravityFlags.Center,
            TextSize = 16
        };
        minutesInput.SetSingleLine(true);
        minutesInputLayout.AddView(minutesInput);
        durationHeader.AddView(minutesInputLayout, new LinearLayout.LayoutParams(Dp(124), -2));
        durationCard.AddView(durationHeader);

        _slider = new SeekBar(this) { Max = 1440, Progress = 30 };
        var slider = _slider;
        slider.ProgressTintList = ColorStateList.ValueOf(PrimaryColor);
        slider.ThumbTintList = ColorStateList.ValueOf(PrimaryColor);
        slider.ProgressBackgroundTintList = ColorStateList.ValueOf(OutlineColor);
        durationCard.AddView(slider, new LinearLayout.LayoutParams(-1, Dp(36)) { TopMargin = Dp(6) });

        var presetsScroll = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false };
        var presets = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var value in new[] { 15, 30, 45, 60, 90, 120 })
        {
            var chip = Label(DurationText.Format(value), 14, PrimaryColor, true);
            chip.Gravity = GravityFlags.Center; chip.SetPadding(Dp(16), 0, Dp(16), 0);
            chip.Clickable = true; chip.Focusable = true;
            chip.ContentDescription = $"Set duration to {DurationText.Format(value)}";
            chip.Click += (_, _) => slider.Progress = value;
            _presetChips.Add((chip, value));
            presets.AddView(chip, new LinearLayout.LayoutParams(-2, Dp(38)) { RightMargin = Dp(8) });
        }
        presetsScroll.AddView(presets); durationCard.AddView(presetsScroll, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(6) });

        _startButton = new MaterialButton(this) { Text = "Start quiet time", TextSize = 16, CornerRadius = Dp(20), InsetTop = 0, InsetBottom = 0 };
        _startButton.SetTextColor(OnPrimaryColor); _startButton.SetTypeface(null, TypefaceStyle.Bold);
        _startButton.BackgroundTintList = ColorStateList.ValueOf(PrimaryColor);
        _startButton.Click += (_, _) => StartTimer(slider.Progress, selectedMode);
        _setupGroup.AddView(_startButton, new LinearLayout.LayoutParams(-1, Dp(56)) { TopMargin = Dp(14) });

        _stopButton = new MaterialButton(this) { Text = "End quiet time now", TextSize = 16, Visibility = ViewStates.Gone, CornerRadius = Dp(20), InsetTop = 0, InsetBottom = 0 };
        _stopButton.SetTextColor(_darkTheme ? Color.Rgb(255, 180, 180) : Color.Rgb(151, 48, 55)); _stopButton.SetTypeface(null, TypefaceStyle.Bold);
        _stopButton.BackgroundTintList = ColorStateList.ValueOf(_darkTheme ? Color.Rgb(83, 38, 42) : Color.Rgb(255, 232, 232));
        _stopButton.Click += (_, _) => { DndScheduler.Cancel(this, true); UpdateStatus(); };
        root.AddView(_stopButton, new LinearLayout.LayoutParams(-1, Dp(56)) { TopMargin = Dp(14) });

        // Shortcut to the next automatic session.
        var nextCard = new LinearLayout(this) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        nextCard.SetGravity(GravityFlags.CenterVertical);
        nextCard.SetPadding(Dp(16), Dp(13), Dp(14), Dp(13)); nextCard.Background = Rounded(CardColor, 22);
        var nextIcon = Label("◷", 18, PrimaryColor, true); nextIcon.Gravity = GravityFlags.Center; nextIcon.Background = Rounded(PrimarySoftColor, 14);
        nextCard.AddView(nextIcon, new LinearLayout.LayoutParams(Dp(38), Dp(38)));
        var nextText = new LinearLayout(this) { Orientation = Orientation.Vertical }; nextText.SetPadding(Dp(12), 0, Dp(8), 0);
        nextText.AddView(Label("Next schedule", 12, MutedColor, true));
        _nextScheduleLabel = Label("", 14, InkColor, true); nextText.AddView(_nextScheduleLabel);
        nextCard.AddView(nextText, new LinearLayout.LayoutParams(0, -2, 1));
        nextCard.AddView(Label("›", 24, MutedColor));
        nextCard.Click += (_, _) => StartActivity(new Intent(this, typeof(ScheduleActivity)));
        root.AddView(nextCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(14) });

        var supportCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
        supportCard.SetPadding(Dp(16), Dp(14), Dp(16), Dp(14)); supportCard.Background = Rounded(CardColor, 22);
        supportCard.AddView(Label("Enjoying QuietMode?", 15, InkColor, true));
        supportCard.AddView(Label("Optional one-time support. Every feature stays available.", 12, MutedColor));
        _supportButton = new MaterialButton(this) { Text = "Checking Google Play price…", Enabled = false, CornerRadius = Dp(16), InsetTop = 0, InsetBottom = 0, TextSize = 14 };
        _supportButton.SetTypeface(null, TypefaceStyle.Bold); _supportButton.SetTextColor(PrimaryColor);
        _supportButton.BackgroundTintList = ColorStateList.ValueOf(PrimarySoftColor);
        supportCard.AddView(_supportButton, new LinearLayout.LayoutParams(-1, Dp(44)) { TopMargin = Dp(10) });
        root.AddView(supportCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });

        var footnote = Label("DND blocks interruptions. Silent switches the phone to vibrate without changing alarms. Your previous sound mode returns automatically.", 12, MutedColor);
        footnote.Gravity = GravityFlags.Center; footnote.SetPadding(Dp(10), Dp(12), Dp(10), 0); root.AddView(footnote);

        var scroll = new ScrollView(this)
        {
            FillViewport = true,
            VerticalScrollBarEnabled = false
        };
        scroll.AddView(root); SetContentView(scroll);
        var syncingDuration = false;
        slider.ProgressChanged += (_, args) =>
        {
            if (!syncingDuration) { syncingDuration = true; minutesInput.Text = DurationText.Format(args.Progress); minutesInput.SetSelection(minutesInput.Text?.Length ?? 0); syncingDuration = false; }
            minutesInputLayout.Error = null;
            _startButton.Enabled = args.Progress > 0; _startButton.Alpha = args.Progress > 0 ? 1f : .45f;
            RefreshPresets(); UpdateStatus();
        };
        minutesInput.TextChanged += (_, _) =>
        {
            if (syncingDuration) return;
            if (!DurationText.TryParse(minutesInput.Text, out var typed) || typed is < 1 or > 1440)
            {
                minutesInputLayout.Error = string.IsNullOrWhiteSpace(minutesInput.Text) ? null : "Up to 24h";
                _startButton.Enabled = false; _startButton.Alpha = .45f; return;
            }
            minutesInputLayout.Error = null;
            syncingDuration = true; slider.Progress = Math.Clamp(typed, 0, 1440); syncingDuration = false;
            _startButton.Enabled = slider.Progress > 0; _startButton.Alpha = slider.Progress > 0 ? 1f : .45f;
        };
        minutesInput.FocusChange += (_, args) =>
        {
            if (!args.HasFocus) minutesInput.Text = DurationText.Format(slider.Progress);
        };
        RefreshPresets();
        _ticker = () => { UpdateStatus(); _handler.PostDelayed(_ticker!, 1000); };
        _supportManager = new SupportManager(this, (message, enabled) => { _supportButton.Text = message; _supportButton.Enabled = enabled; _supportButton.Alpha = enabled ? 1f : .72f; });
        _supportButton.Click += (_, _) => _supportManager.LaunchPurchase();
        _ = _supportManager.InitializeAsync();
    }

    void RefreshPresets()
    {
        foreach (var (chip, minutes) in _presetChips)
        {
            var selected = _slider.Progress == minutes;
            chip.Background = Rounded(selected ? PrimaryColor : PrimarySoftColor, 19);
            chip.SetTextColor(selected ? OnPrimaryColor : PrimaryColor);
        }
    }

    void RefreshNextSchedule()
    {
        var next = ScheduleManager.Load(this).Where(x => x.Enabled)
            .Select(x => (Schedule: x, At: ScheduleManager.GetNextOccurrence(x)))
            .OrderBy(x => x.At).FirstOrDefault();
        _nextScheduleLabel.Text = next.Schedule is null
            ? "None yet · tap to create a routine"
            : $"{next.Schedule.Title} · {FormatWhen(next.At)}";
    }

    static string FormatWhen(DateTime at)
    {
        if (at.Date == DateTime.Today) return $"today {at:h:mm tt}";
        if (at.Date == DateTime.Today.AddDays(1)) return $"tomorrow {at:h:mm tt}";
        return $"{at:ddd} {at:h:mm tt}";
    }

    static string FormatEnd(DateTime end) =>
        end.Date == DateTime.Today ? $"{end:h:mm tt}" : end.Date == DateTime.Today.AddDays(1) ? $"{end:h:mm tt} tomorrow" : $"{end:ddd h:mm tt}";

    TextView Label(string text, float size, Color color, bool bold = false)
    {
        var view = new TextView(this) { Text = text, TextSize = size }; view.SetTextColor(color);
        if (bold) view.SetTypeface(null, TypefaceStyle.Bold); return view;
    }

    GradientDrawable Rounded(Color color, int radius)
    {
        var drawable = new GradientDrawable(); drawable.SetColor(color); drawable.SetCornerRadius(Dp(radius)); return drawable;
    }

    GradientDrawable Outlined(Color fill, Color stroke, int radius)
    {
        var drawable = Rounded(fill, radius); drawable.SetStroke(Dp(2), stroke); return drawable;
    }

    MaterialButton NavButton(string text, bool selected)
    {
        var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0, TextSize = 14 };
        button.SetTypeface(null, TypefaceStyle.Bold); button.SetTextColor(selected ? OnPrimaryColor : MutedColor);
        button.BackgroundTintList = ColorStateList.ValueOf(selected ? PrimaryColor : Color.Transparent); return button;
    }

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
        _setupGroup.Visibility = active ? ViewStates.Gone : ViewStates.Visible;
        _stopButton.Visibility = active ? ViewStates.Visible : ViewStates.Gone;
        if (!active)
        {
            var minutes = _slider.Progress;
            _statusPill.Text = "●  Ready";
            _statusPill.SetTextColor(MutedColor); _statusPill.Background = Rounded(PageColor, 14);
            _ring.SetColors(PrimarySoftColor, PrimaryColor);
            _ring.Fraction = minutes > 0 ? 1f : 0f;
            _minutesLabel.Text = DurationText.Format(minutes);
            _ringCaption.Text = minutes > 0 ? $"until {FormatEnd(DateTime.Now.AddMinutes(minutes))}" : "Pick a duration";
            _statusTitle.Text = "Choose a mode and duration, then start";
            _statusTitle.SetTextColor(MutedColor);
            return;
        }
        var span = TimeSpan.FromMilliseconds(remaining);
        var clock = span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:D2}:{span.Seconds:D2}" : $"{span.Minutes:D2}:{span.Seconds:D2}";
        var modeName = DndScheduler.GetActiveMode(this) == QuietMode.Silent ? "Silent" : "Do Not Disturb";
        var total = Math.Max(remaining, DndScheduler.GetSessionLengthMilliseconds(this));
        var end = DateTimeOffset.FromUnixTimeMilliseconds(DndScheduler.GetEndUnixMilliseconds(this)).LocalDateTime;
        _statusPill.Text = $"●  {modeName} on";
        _statusPill.SetTextColor(ActiveColor); _statusPill.Background = Rounded(ActiveSoftColor, 14);
        _ring.SetColors(ActiveSoftColor, ActiveColor);
        _ring.Fraction = total > 0 ? (float)remaining / total : 0f;
        _minutesLabel.Text = clock;
        _ringCaption.Text = $"ends {FormatEnd(end)}";
        _statusTitle.Text = DndScheduler.GetActiveTitle(this);
        _statusTitle.SetTextColor(InkColor);
    }
}
