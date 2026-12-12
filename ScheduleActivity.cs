using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using Google.Android.Material.BottomSheet;
using Google.Android.Material.Button;
using Google.Android.Material.Card;
using Google.Android.Material.TextField;
using Orientation = Android.Widget.Orientation;

namespace DndTimer;

[Activity(Label = "Schedules", Exported = false, Theme = "@style/AppTheme")]
public sealed class ScheduleActivity : AppCompatActivity
{
    bool _darkTheme;
    Color Surface => _darkTheme ? Color.Rgb(20, 19, 23) : Color.Rgb(248, 247, 252);
    Color SurfaceContainer => _darkTheme ? Color.Rgb(43, 41, 48) : Color.White;
    Color OnSurface => _darkTheme ? Color.Rgb(242, 239, 247) : Color.Rgb(31, 31, 38);
    Color OnSurfaceVariant => _darkTheme ? Color.Rgb(195, 190, 202) : Color.Rgb(101, 99, 112);
    Color Primary => _darkTheme ? Color.Rgb(207, 189, 255) : Color.Rgb(92, 75, 168);
    Color PrimaryContainer => _darkTheme ? Color.Rgb(58, 49, 80) : Color.Rgb(235, 229, 255);
    Color Success => _darkTheme ? Color.Rgb(143, 220, 185) : Color.Rgb(36, 122, 82);
    Color Warning => _darkTheme ? Color.Rgb(255, 184, 108) : Color.Rgb(139, 80, 0);
    LinearLayout _list = null!, _readinessItems = null!;
    TextView _count = null!, _readinessTitle = null!;
    MaterialButton _fixSetup = null!, _addButton = null!;
    MaterialCardView _pauseCard = null!;
    TextView _pauseTitle = null!, _pauseDetail = null!;
    MaterialButton _pauseButton = null!, _resumeButton = null!;
    SwipeNavigator _swipe = null!;
    View? _content;
    float _density;
    int Dp(int value) => (int)(value * _density);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _darkTheme = ThemeManager.IsDark(this);
        Delegate.SetLocalNightMode(_darkTheme ? AppCompatDelegate.ModeNightYes : AppCompatDelegate.ModeNightNo);
        _density = Resources?.DisplayMetrics?.Density ?? 1f;
        Window?.SetStatusBarColor(Surface);
        Window?.SetNavigationBarColor(Surface);
        if (!_darkTheme && Build.VERSION.SdkInt >= BuildVersionCodes.M)
            Window!.DecorView.SystemUiVisibility = (StatusBarVisibility)SystemUiFlags.LightStatusBar;
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(18), Dp(52), Dp(18), Dp(28)); root.SetBackgroundColor(Surface);

        var header = Row();
        var back = IconButton("‹"); back.ContentDescription = "Back"; back.Click += (_, _) => Finish();
        header.AddView(back, new LinearLayout.LayoutParams(Dp(48), Dp(48)));
        var heading = Column(); heading.AddView(Text("Schedules", 26, OnSurface, true));
        _count = Text("0 of 10 schedules", 13, OnSurfaceVariant); heading.AddView(_count);
        header.AddView(heading, new LinearLayout.LayoutParams(0, -2, 1)); root.AddView(header);

        var navCard = Card(SurfaceContainer); var nav = Row(); nav.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        var timerTab = NavButton("Timer", selected: false); timerTab.ContentDescription = "Open timer"; timerTab.Click += (_, _) => Finish();
        var schedulesTab = NavButton("Schedules", selected: true); schedulesTab.ContentDescription = "Schedules, current screen";
        nav.AddView(timerTab, new LinearLayout.LayoutParams(0, Dp(50), 1)); nav.AddView(schedulesTab, new LinearLayout.LayoutParams(0, Dp(50), 1)); navCard.AddView(nav);
        root.AddView(navCard, new LinearLayout.LayoutParams(-1, Dp(62)) { TopMargin = Dp(16) });

        var readinessCard = Card(PrimaryContainer);
        var readinessContent = Column(); readinessContent.SetPadding(Dp(16), Dp(15), Dp(16), Dp(12));
        _readinessTitle = Text("Background setup", 16, Primary, true); readinessContent.AddView(_readinessTitle);
        _readinessItems = Column(); readinessContent.AddView(_readinessItems);
        _fixSetup = new MaterialButton(this) { Text = "Fix setup" };
        _fixSetup.SetTextColor(Primary); _fixSetup.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent);
        _fixSetup.Click += (_, _) => FixNextMissingPermission(); readinessContent.AddView(_fixSetup, new LinearLayout.LayoutParams(-2, Dp(48)));
        readinessCard.AddView(readinessContent); root.AddView(readinessCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(20) });

        _pauseCard = Card(SurfaceContainer);
        var pauseContent = Column(); pauseContent.SetPadding(Dp(16), Dp(15), Dp(16), Dp(10));
        _pauseTitle = Text("Pause schedules", 16, OnSurface, true); pauseContent.AddView(_pauseTitle);
        _pauseDetail = Text("", 13, OnSurfaceVariant); _pauseDetail.SetPadding(0, Dp(4), 0, 0); pauseContent.AddView(_pauseDetail);
        var pauseActions = Row();
        _pauseButton = new MaterialButton(this) { Text = "Pause for days", CornerRadius = Dp(16), InsetTop = 0, InsetBottom = 0 };
        _pauseButton.SetTextColor(Primary); _pauseButton.BackgroundTintList = ColorStateList.ValueOf(PrimaryContainer);
        _pauseButton.Click += (_, _) => ShowPauseDialog();
        pauseActions.AddView(_pauseButton, new LinearLayout.LayoutParams(-2, Dp(44)) { RightMargin = Dp(8) });
        _resumeButton = new MaterialButton(this) { Text = "Resume now", CornerRadius = Dp(16), InsetTop = 0, InsetBottom = 0 };
        _resumeButton.SetTextColor(Primary); _resumeButton.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent);
        _resumeButton.Click += (_, _) =>
        {
            ScheduleManager.ResumeNow(this); RefreshPause(); Rebuild();
            Toast.MakeText(this, "Schedules are running again", ToastLength.Short)?.Show();
        };
        pauseActions.AddView(_resumeButton, new LinearLayout.LayoutParams(-2, Dp(44)));
        pauseContent.AddView(pauseActions, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
        _pauseCard.AddView(pauseContent); root.AddView(_pauseCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(12) });

        var section = Row(); section.AddView(Text("Your schedules", 18, OnSurface, true), new LinearLayout.LayoutParams(0, -2, 1));
        var sectionCount = Text("Tap a schedule to edit", 12, OnSurfaceVariant); section.AddView(sectionCount);
        root.AddView(section, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(24), BottomMargin = Dp(2) });
        _list = Column(); root.AddView(_list);

        _addButton = FilledButton("＋  Add schedule"); _addButton.Click += (_, _) =>
        {
            if (ScheduleManager.Load(this).Count >= 10) Toast.MakeText(this, "Maximum 10 schedules reached", ToastLength.Short)?.Show();
            else ShowEditor(null);
        };
        root.AddView(_addButton, new LinearLayout.LayoutParams(-1, Dp(58)) { TopMargin = Dp(18) });
        var scroll = new ScrollView(this) { FillViewport = true }; scroll.AddView(root); SetContentView(scroll); _content = scroll;
        // Swipe right anywhere on the Schedules screen to go back to the Timer.
        _swipe = new SwipeNavigator(this, onSwipeLeft: null, onSwipeRight: Finish);
    }

    public override void Finish()
    {
        base.Finish();
#pragma warning disable CA1422 // Still supported on Android 14+; keeps one code path for every version.
        OverridePendingTransition(Resource.Animation.slide_in_left, Resource.Animation.slide_out_right);
#pragma warning restore CA1422
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e is not null && _swipe is not null && _swipe.Handle(e, _content))
        {
            // The swipe closed this screen, so cancel the touch for whatever was under the finger.
            var cancel = MotionEvent.Obtain(e)!;
            cancel.Action = MotionEventActions.Cancel;
            base.DispatchTouchEvent(cancel);
            cancel.Recycle();
            return true;
        }
        return base.DispatchTouchEvent(e);
    }

    protected override void OnResume()
    {
        base.OnResume();
        ScheduleManager.RescheduleAll(this);
        RefreshReadiness(); RefreshPause(); Rebuild();
    }

    void RefreshPause()
    {
        var resumesAt = ScheduleManager.GetPausedUntil(this);
        if (resumesAt is null)
        {
            _pauseCard.SetCardBackgroundColor(SurfaceContainer);
            _pauseTitle.Text = "Pause schedules"; _pauseTitle.SetTextColor(OnSurface);
            _pauseDetail.Text = "Take a break for a few days. Your schedules switch back on by themselves.";
            _pauseButton.Text = "Pause for days"; _pauseButton.ContentDescription = "Pause all schedules for a number of days";
            _resumeButton.Visibility = ViewStates.Gone;
            return;
        }
        _pauseCard.SetCardBackgroundColor(PrimaryContainer);
        _pauseTitle.Text = "Schedules paused"; _pauseTitle.SetTextColor(Warning);
        _pauseDetail.Text = $"No schedule runs until they start again {FormatResume(resumesAt.Value)}.";
        _pauseButton.Text = "Change days"; _pauseButton.ContentDescription = "Change how many days schedules stay paused";
        _resumeButton.Visibility = ViewStates.Visible;
    }

    static string FormatResume(DateTime resumesAt)
    {
        var day = resumesAt.Date;
        var when = day == DateTime.Today.AddDays(1) ? $"tomorrow, {resumesAt:ddd d MMM}" : $"on {resumesAt:dddd, d MMM}";
        return resumesAt.TimeOfDay == TimeSpan.Zero ? when : $"{when} at {resumesAt:h:mm tt}";
    }

    void ShowPauseDialog()
    {
        var current = ScheduleManager.GetPausedUntil(this);
        var startDays = current is null ? 1 : Math.Clamp((int)(current.Value.Date - DateTime.Today).TotalDays, 1, ScheduleManager.MaxPauseDays);
        var content = Column(); content.SetPadding(Dp(24), Dp(8), Dp(24), 0);
        content.AddView(Text("How many days should your schedules stay off? Today counts as day 1.", 14, OnSurfaceVariant));

        var daysLayout = new TextInputLayout(this) { Hint = "Number of days" };
        var daysInput = new TextInputEditText(daysLayout.Context) { Text = startDays.ToString(), InputType = InputTypes.ClassNumber, Gravity = GravityFlags.Center, TextSize = 18 };
        daysInput.SetSingleLine(true); daysInput.SetFilters([new InputFilterLengthFilter(3)]);
        daysLayout.AddView(daysInput);

        var quickRow = Row();
        foreach (var (label, days) in new[] { ("1 day", 1), ("2 days", 2), ("3 days", 3), ("1 week", 7) })
        {
            var chip = new MaterialButton(this) { Text = label, CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0, TextSize = 13 };
            chip.SetMinWidth(0); chip.SetPadding(Dp(4), 0, Dp(4), 0); chip.SetAllCaps(false);
            chip.SetTextColor(Primary); chip.BackgroundTintList = ColorStateList.ValueOf(PrimaryContainer);
            chip.ContentDescription = $"Pause for {label}";
            chip.Click += (_, _) => { daysInput.Text = days.ToString(); daysInput.SetSelection(daysInput.Text?.Length ?? 0); };
            quickRow.AddView(chip, new LinearLayout.LayoutParams(0, Dp(40), 1) { LeftMargin = Dp(3), RightMargin = Dp(3) });
        }
        content.AddView(quickRow, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(14) });
        content.AddView(daysLayout, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
        var preview = Text("", 14, Primary, true); preview.SetPadding(0, Dp(8), 0, Dp(4)); content.AddView(preview);

        bool TryReadDays(out int days) =>
            int.TryParse(daysInput.Text, out days) && days >= 1 && days <= ScheduleManager.MaxPauseDays;
        void RefreshPreview()
        {
            if (TryReadDays(out var days))
            {
                daysLayout.Error = null;
                preview.Text = $"Schedules start again {FormatResume(ScheduleManager.GetPauseEnd(days))}";
            }
            else
            {
                daysLayout.Error = string.IsNullOrWhiteSpace(daysInput.Text) ? null : $"Enter 1 to {ScheduleManager.MaxPauseDays} days";
                preview.Text = "";
            }
        }
        daysInput.TextChanged += (_, _) => RefreshPreview(); RefreshPreview();

        var dialog = new AndroidX.AppCompat.App.AlertDialog.Builder(this)
            .SetTitle(current is null ? "Pause all schedules" : "Change pause")
            .SetView(content)
            .SetNegativeButton("Cancel", (_, _) => { })
            .SetPositiveButton("Pause", (_, _) => { })
            .Create();
        dialog.Show();
        // Replace the default handler so the dialog stays open while the number is invalid.
        dialog.GetButton((int)DialogButtonType.Positive)!.Click += (_, _) =>
        {
            if (!TryReadDays(out var days))
            {
                daysLayout.Error = $"Enter 1 to {ScheduleManager.MaxPauseDays} days"; daysInput.RequestFocus(); return;
            }
            var resumesAt = ScheduleManager.PauseForDays(this, days);
            dialog.Dismiss(); RefreshPause(); Rebuild();
            Toast.MakeText(this, $"Schedules paused. They start again {FormatResume(resumesAt)}.", ToastLength.Long)?.Show();
        };
    }

    void RefreshReadiness()
    {
        _readinessItems.RemoveAllViews();
        AddReadiness("Sound mode control", ScheduleManager.HasDndAccess(this));
        AddReadiness("Notifications allowed", ScheduleManager.HasNotificationAccess(this));
        AddReadiness("Exact alarms allowed", ScheduleManager.HasExactAlarmAccess(this));
        var ready = ScheduleManager.IsBackgroundReady(this);
        _readinessTitle.Text = ready ? "Ready for automatic schedules" : "Background setup required";
        _readinessTitle.SetTextColor(ready ? Success : Primary);
        _fixSetup.Visibility = ready ? ViewStates.Gone : ViewStates.Visible;
    }

    void AddReadiness(string label, bool ready)
    {
        var line = Text($"{(ready ? "✓" : "!")}   {label}", 13, ready ? Success : Warning, true);
        line.SetPadding(0, Dp(9), 0, 0); _readinessItems.AddView(line);
    }

    void FixNextMissingPermission()
    {
        if (!ScheduleManager.HasDndAccess(this))
        {
            StartActivity(new Intent(Settings.ActionNotificationPolicyAccessSettings)); return;
        }
        if (!ScheduleManager.HasNotificationAccess(this) && Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
            RequestPermissions([Android.Manifest.Permission.PostNotifications], 2201); return;
        }
        if (!ScheduleManager.HasExactAlarmAccess(this) && Build.VERSION.SdkInt >= BuildVersionCodes.S)
        {
            try { StartActivity(new Intent(Settings.ActionRequestScheduleExactAlarm, Android.Net.Uri.Parse($"package:{PackageName}"))); }
            catch (ActivityNotFoundException) { }
        }
    }

    void Rebuild()
    {
        _list.RemoveAllViews();
        var items = ScheduleManager.Load(this).OrderBy(x => x.Hour).ThenBy(x => x.Minute).ToList();
        _count.Text = $"{items.Count} of 10 schedules"; _addButton.Enabled = items.Count < 10;
        if (items.Count == 0)
        {
            var empty = Text("No schedules yet\nCreate a quiet-time routine for the days you choose.", 15, OnSurfaceVariant);
            empty.Gravity = GravityFlags.Center; empty.SetPadding(0, Dp(40), 0, Dp(30)); _list.AddView(empty); return;
        }
        foreach (var item in items) _list.AddView(BuildScheduleCard(item), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
    }

    View BuildScheduleCard(DndSchedule item)
    {
        var card = Card(SurfaceContainer); card.Clickable = true; card.Focusable = true; card.Click += (_, _) => ShowEditor(item);
        var content = Column(); content.SetPadding(Dp(16), Dp(15), Dp(12), Dp(13));
        var top = Row(); var details = Column(); details.AddView(Text(item.Title, 18, OnSurface, true));
        var time = DateTime.Today.AddHours(item.Hour).AddMinutes(item.Minute).ToString("h:mm tt"); details.AddView(Text(time, 22, OnSurface, true));
        details.AddView(Text($"{FormatMode(item.Mode)} · {FormatDuration(item.DurationMinutes)} · {FormatDays(item.DaysMask)}", 13, OnSurfaceVariant)); top.AddView(details, new LinearLayout.LayoutParams(0, -2, 1));
        var toggle = new Switch(this) { Checked = item.Enabled, ContentDescription = $"Enable {item.Title}" };
        toggle.CheckedChange += (_, args) =>
        {
            if (args.IsChecked && !ScheduleManager.IsBackgroundReady(this))
            {
                toggle.Checked = false; Toast.MakeText(this, "Complete background setup before enabling schedules", ToastLength.Long)?.Show(); FixNextMissingPermission(); return;
            }
            item.Enabled = args.IsChecked; ScheduleManager.Save(this, item); Rebuild();
        };
        top.AddView(toggle); content.AddView(top);
        var next = item.Enabled ? $"Next run: {FormatNextRun(ScheduleManager.GetNextOccurrence(this, item))}" : "Off";
        var nextLabel = Text($"◷  {next}", 12, item.Enabled ? Success : OnSurfaceVariant, true); nextLabel.SetPadding(0, Dp(12), 0, 0); content.AddView(nextLabel);
        card.AddView(content); return card;
    }

    string FormatNextRun(DateTime next)
    {
        if (next.Date == DateTime.Today) return $"today at {next:h:mm tt}";
        if (next.Date == DateTime.Today.AddDays(1)) return $"tomorrow at {next:h:mm tt}";
        if (next.Date < DateTime.Today.AddDays(7)) return $"{next:dddd} at {next:h:mm tt}";
        return $"{next:ddd d MMM} at {next:h:mm tt}";
    }

    static string FormatDays(int mask)
    {
        if (mask == 0 || mask == DndSchedule.EveryDay) return "Every day";
        const int weekdays = 0b0111110;
        const int weekend = 0b1000001;
        if (mask == weekdays) return "Weekdays";
        if (mask == weekend) return "Weekends";
        string[] names = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
        return string.Join(", ", names.Where((_, day) => (mask & (1 << day)) != 0));
    }

    static string FormatDuration(int totalMinutes) => DurationText.Format(totalMinutes);
    static string FormatMode(QuietMode mode) => mode == QuietMode.Silent ? "Silent" : "DND";

    void ShowEditor(DndSchedule? existing)
    {
        var model = existing is null ? new DndSchedule { Hour = DateTime.Now.Hour, Minute = DateTime.Now.Minute, DurationMinutes = 30 } : new DndSchedule
        { Id = existing.Id, Title = existing.Title, Hour = existing.Hour, Minute = existing.Minute, DurationMinutes = existing.DurationMinutes, Mode = existing.Mode, DaysMask = existing.DaysMask == 0 ? DndSchedule.EveryDay : existing.DaysMask, Enabled = existing.Enabled };
        var dialog = new BottomSheetDialog(this); var form = Column(); form.SetPadding(Dp(20), Dp(12), Dp(20), Dp(24)); form.SetBackgroundColor(Surface);
        var handle = new Space(this); handle.SetBackgroundColor(Color.Rgb(121, 116, 126));
        var handleParams = new LinearLayout.LayoutParams(Dp(34), Dp(4)) { Gravity = GravityFlags.CenterHorizontal, BottomMargin = Dp(16) }; form.AddView(handle, handleParams);
        form.AddView(Text(existing is null ? "New schedule" : "Edit schedule", 25, OnSurface, true));

        var titleLayout = new TextInputLayout(this) { Hint = "Title" }; var title = new TextInputEditText(titleLayout.Context) { Text = model.Title == "Quiet time" ? "" : model.Title };
        title.SetFilters([new InputFilterLengthFilter(40)]);
        title.SetSingleLine(true); titleLayout.AddView(title); form.AddView(titleLayout, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(18) });
        form.AddView(Text("Quiet mode", 16, OnSurface, true), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(18) });
        form.AddView(Text("Choose how this schedule handles interruptions", 12, OnSurfaceVariant));
        var selectedMode = model.Mode;
        var modeRow = Row();
        var dndMode = new MaterialButton(this) { Text = "Do Not Disturb\nBlock interruptions", CornerRadius = Dp(17), InsetTop = 0, InsetBottom = 0 };
        var silentMode = new MaterialButton(this) { Text = "Silent\nVibrate, no ringtone", CornerRadius = Dp(17), InsetTop = 0, InsetBottom = 0 };
        dndMode.SetAllCaps(false); silentMode.SetAllCaps(false);
        void RefreshMode()
        {
            foreach (var pair in new[] { (Button: dndMode, Mode: QuietMode.DoNotDisturb), (Button: silentMode, Mode: QuietMode.Silent) })
            {
                var selected = selectedMode == pair.Mode;
                pair.Button.BackgroundTintList = ColorStateList.ValueOf(selected ? PrimaryContainer : SurfaceContainer);
                pair.Button.SetTextColor(selected ? Primary : OnSurfaceVariant);
                pair.Button.StrokeWidth = selected ? Dp(2) : 0; pair.Button.StrokeColor = ColorStateList.ValueOf(Primary);
                pair.Button.ContentDescription = $"{pair.Button.Text} mode, {(selected ? "selected" : "not selected")}";
            }
        }
        dndMode.Click += (_, _) => { selectedMode = QuietMode.DoNotDisturb; RefreshMode(); };
        silentMode.Click += (_, _) => { selectedMode = QuietMode.Silent; RefreshMode(); };
        modeRow.AddView(dndMode, new LinearLayout.LayoutParams(0, Dp(70), 1) { RightMargin = Dp(5) }); modeRow.AddView(silentMode, new LinearLayout.LayoutParams(0, Dp(70), 1) { LeftMargin = Dp(5) });
        form.AddView(modeRow, new LinearLayout.LayoutParams(-1, Dp(78)) { TopMargin = Dp(8) }); RefreshMode();
        form.AddView(Text("Start time", 13, OnSurfaceVariant, true), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(16) });
        var timeCard = Card(SurfaceContainer); var timeRow = Row(); timeRow.SetPadding(Dp(12), Dp(8), Dp(12), Dp(8));
        var wheelContext = new ContextThemeWrapper(this, _darkTheme ? Resource.Style.DarkTimeWheel : Resource.Style.LightTimeWheel);
        var hourPicker = new NumberPicker(wheelContext) { MinValue = 1, MaxValue = 12, WrapSelectorWheel = true };
        var minutePicker = new NumberPicker(wheelContext) { MinValue = 0, MaxValue = 59, WrapSelectorWheel = true };
        minutePicker.SetDisplayedValues(Enumerable.Range(0, 60).Select(x => x.ToString("D2")).ToArray());
        var periodPicker = new NumberPicker(wheelContext) { MinValue = 0, MaxValue = 1, WrapSelectorWheel = false };
        periodPicker.SetDisplayedValues(["AM", "PM"]);
        hourPicker.Value = model.Hour % 12 == 0 ? 12 : model.Hour % 12;
        minutePicker.Value = model.Minute; periodPicker.Value = model.Hour >= 12 ? 1 : 0;
        EditText? hourInput = null, minuteInput = null;
        foreach (var wheel in new[] { hourPicker, minutePicker, periodPicker })
        {
            wheel.DescendantFocusability = DescendantFocusability.AfterDescendants;
            wheel.SetBackgroundColor(Color.Transparent);
            wheel.SetOnLongPressUpdateInterval(45);
            for (var child = 0; child < wheel.ChildCount; child++)
                if (wheel.GetChildAt(child) is EditText valueText)
                {
                    valueText.SetTextColor(_darkTheme ? Color.White : Color.Black);
                    if (wheel == hourPicker) hourInput = valueText;
                    else if (wheel == minutePicker) minuteInput = valueText;
                }
            timeRow.AddView(wheel, new LinearLayout.LayoutParams(0, Dp(142), 1));
        }
        timeCard.AddView(timeRow); form.AddView(timeCard, new LinearLayout.LayoutParams(-1, Dp(158)) { TopMargin = Dp(8) });
        form.AddView(Text("Scroll, hold, or tap a value to type", 12, OnSurfaceVariant));

        var durationRow = Row(); var durationText = Column(); durationText.AddView(Text("Duration", 17, OnSurface, true)); durationText.AddView(Text("Enter hours, minutes, or both", 12, OnSurfaceVariant)); durationRow.AddView(durationText, new LinearLayout.LayoutParams(0, -2, 1));
        var durationInputLayout = new TextInputLayout(this) { Hint = "Duration" };
        var durationInput = new TextInputEditText(durationInputLayout.Context) { Text = DurationText.Format(model.DurationMinutes), InputType = InputTypes.ClassText, Gravity = GravityFlags.Center };
        durationInput.SetSingleLine(true); durationInputLayout.AddView(durationInput); durationRow.AddView(durationInputLayout, new LinearLayout.LayoutParams(Dp(130), -2));
        form.AddView(durationRow, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(16) });
        var duration = new SeekBar(this) { Max = 1439, Progress = Math.Clamp(model.DurationMinutes, 1, 1440) - 1 }; duration.ProgressTintList = ColorStateList.ValueOf(Primary); duration.ThumbTintList = ColorStateList.ValueOf(Primary);
        var syncingDuration = false;
        duration.ProgressChanged += (_, args) => { if (!syncingDuration) { syncingDuration = true; durationInput.Text = DurationText.Format(args.Progress + 1); durationInput.SetSelection(durationInput.Text?.Length ?? 0); syncingDuration = false; } };
        durationInput.TextChanged += (_, _) => { if (!syncingDuration && DurationText.TryParse(durationInput.Text, out var typed)) { syncingDuration = true; duration.Progress = Math.Clamp(typed, 1, 1440) - 1; syncingDuration = false; } };
        durationInput.FocusChange += (_, args) => { if (!args.HasFocus) durationInput.Text = DurationText.Format(duration.Progress + 1); };
        var durationExample = Text("1m–24h  ·  Example: 1h 30m", 11, OnSurfaceVariant);
        durationExample.Gravity = GravityFlags.Right; form.AddView(durationExample);
        var offTimeRow = Row(); offTimeRow.SetPadding(Dp(14), Dp(11), Dp(14), Dp(11)); offTimeRow.SetBackgroundColor(SurfaceContainer);
        offTimeRow.AddView(Text("Scheduled off time", 14, OnSurfaceVariant, true), new LinearLayout.LayoutParams(0, -2, 1));
        var offTime = Text("", 16, OnSurface, true); offTimeRow.AddView(offTime); form.AddView(offTimeRow, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(8) });
        void RefreshOffTime()
        {
            var shownHour = int.TryParse(hourInput?.Text, out var typedHour) && typedHour is >= 1 and <= 12 ? typedHour : hourPicker.Value;
            var shownMinute = int.TryParse(minuteInput?.Text, out var typedMinute) && typedMinute is >= 0 and <= 59 ? typedMinute : minutePicker.Value;
            var startHour = (shownHour % 12) + (periodPicker.Value == 1 ? 12 : 0);
            var startsAt = DateTime.Today.AddHours(startHour).AddMinutes(shownMinute);
            var endsAt = startsAt.AddMinutes(duration.Progress + 1);
            offTime.Text = endsAt.ToString("h:mm tt") + (endsAt.Date > startsAt.Date ? " tomorrow" : "");
        }
        hourPicker.ValueChanged += (_, _) => RefreshOffTime(); minutePicker.ValueChanged += (_, _) => RefreshOffTime(); periodPicker.ValueChanged += (_, _) => RefreshOffTime();
        if (hourInput is not null) hourInput.TextChanged += (_, _) => RefreshOffTime();
        if (minuteInput is not null) minuteInput.TextChanged += (_, _) => RefreshOffTime();
        duration.ProgressChanged += (_, _) => RefreshOffTime(); RefreshOffTime();
        form.AddView(Text("Repeat on", 16, OnSurface, true), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(18) });
        var daysRow = Row(); var selectedDays = model.DaysMask == 0 ? DndSchedule.EveryDay : model.DaysMask;
        string[] dayNames = ["S", "M", "T", "W", "T", "F", "S"];
        var dayButtons = new List<MaterialButton>();
        void RefreshDays()
        {
            for (var day = 0; day < dayButtons.Count; day++)
            {
                var selected = (selectedDays & (1 << day)) != 0;
                dayButtons[day].BackgroundTintList = ColorStateList.ValueOf(selected ? Primary : SurfaceContainer);
                dayButtons[day].SetTextColor(selected ? Color.White : OnSurfaceVariant);
                dayButtons[day].ContentDescription = $"{new DateTime(2023, 1, 1).AddDays(day):dddd}, {(selected ? "selected" : "not selected")}";
            }
        }
        for (var day = 0; day < 7; day++)
        {
            var dayIndex = day;
            var button = new MaterialButton(this) { Text = dayNames[day], CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0 };
            button.SetMinWidth(0); button.SetPadding(0, 0, 0, 0);
            button.Click += (_, _) => { var bit = 1 << dayIndex; if ((selectedDays & bit) != 0 && selectedDays == bit) { Toast.MakeText(this, "Select at least one day", ToastLength.Short)?.Show(); return; } selectedDays ^= bit; RefreshDays(); };
            dayButtons.Add(button); daysRow.AddView(button, new LinearLayout.LayoutParams(0, Dp(44), 1) { LeftMargin = day == 0 ? 0 : Dp(3), RightMargin = day == 6 ? 0 : Dp(3) });
        }
        RefreshDays(); form.AddView(daysRow, new LinearLayout.LayoutParams(-1, Dp(52)) { TopMargin = Dp(8), BottomMargin = Dp(4) });

        var save = FilledButton("Save schedule"); save.Click += (_, _) =>
        {
            var enteredHour = hourPicker.Value;
            if (hourInput?.HasFocus == true && (!int.TryParse(hourInput.Text, out enteredHour) || enteredHour is < 1 or > 12))
            {
                Toast.MakeText(this, "Enter an hour from 1 to 12", ToastLength.Short)?.Show(); hourInput?.RequestFocus(); return;
            }
            var enteredMinute = minutePicker.Value;
            if (minuteInput?.HasFocus == true && (!int.TryParse(minuteInput.Text, out enteredMinute) || enteredMinute is < 0 or > 59))
            {
                Toast.MakeText(this, "Enter minutes from 00 to 59", ToastLength.Short)?.Show(); minuteInput?.RequestFocus(); return;
            }
            hourPicker.Value = enteredHour; minutePicker.Value = enteredMinute;
            hourInput?.ClearFocus(); minuteInput?.ClearFocus();
            enteredHour = hourPicker.Value; enteredMinute = minutePicker.Value;
            if (!DurationText.TryParse(durationInput.Text, out var enteredDuration) || enteredDuration is < 1 or > 1440)
            {
                durationInputLayout.Error = "Enter up to 24h, for example 1h 30m"; durationInput.RequestFocus(); return;
            }
            model.Title = string.IsNullOrWhiteSpace(title.Text) ? "Quiet time" : title.Text.Trim();
            model.Hour = (enteredHour % 12) + (periodPicker.Value == 1 ? 12 : 0); model.Minute = enteredMinute;
            model.DurationMinutes = enteredDuration; model.Mode = selectedMode; model.DaysMask = selectedDays;
            if (existing is null) model.Enabled = ScheduleManager.IsBackgroundReady(this);
            ScheduleManager.Save(this, model); dialog.Dismiss(); RefreshReadiness(); Rebuild();
            Toast.MakeText(this, existing is null ? "Schedule created" : "Schedule updated", ToastLength.Short)?.Show();
            if (!ScheduleManager.IsBackgroundReady(this)) { Toast.MakeText(this, "Schedule saved paused. Complete background setup to enable it.", ToastLength.Long)?.Show(); FixNextMissingPermission(); }
        };
        form.AddView(save, new LinearLayout.LayoutParams(-1, Dp(58)) { TopMargin = Dp(16) });
        if (existing is not null)
        {
            var delete = new MaterialButton(this) { Text = "Delete schedule" }; delete.SetTextColor(Color.Rgb(179, 38, 30)); delete.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent);
            delete.Click += (_, _) =>
            {
                new AndroidX.AppCompat.App.AlertDialog.Builder(this)
                    .SetTitle("Delete this schedule?")
                    .SetMessage($"{existing.Title} will no longer run automatically.")
                    .SetNegativeButton("Keep", (_, _) => { })
                    .SetPositiveButton("Delete", (_, _) => { ScheduleManager.Delete(this, existing.Id); dialog.Dismiss(); Rebuild(); Toast.MakeText(this, "Schedule deleted", ToastLength.Short)?.Show(); })
                    .Show();
            }; form.AddView(delete, new LinearLayout.LayoutParams(-1, Dp(50)));
        }
        var scroll = new ScrollView(this) { FillViewport = true, VerticalScrollBarEnabled = true };
        scroll.SetBackgroundColor(Surface); scroll.AddView(form); dialog.SetContentView(scroll); dialog.Show();
        var sheet = dialog.FindViewById<FrameLayout>(Resource.Id.design_bottom_sheet);
        if (sheet is not null)
        {
            sheet.LayoutParameters!.Height = ViewGroup.LayoutParams.MatchParent;
            sheet.RequestLayout();
            var behavior = BottomSheetBehavior.From(sheet); behavior.State = BottomSheetBehavior.StateExpanded; behavior.SkipCollapsed = true;
        }
    }

    LinearLayout Row() { var v = new LinearLayout(this) { Orientation = Orientation.Horizontal }; v.SetGravity(GravityFlags.CenterVertical); return v; }
    LinearLayout Column() => new(this) { Orientation = Orientation.Vertical };
    TextView Text(string value, float size, Color color, bool bold = false) { var v = new TextView(this) { Text = value, TextSize = size }; v.SetTextColor(color); if (bold) v.SetTypeface(null, TypefaceStyle.Bold); return v; }
    MaterialCardView Card(Color color) { var card = new MaterialCardView(this) { Radius = Dp(20), CardElevation = 0 }; card.SetCardBackgroundColor(color); return card; }
    MaterialButton FilledButton(string text) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0 }; button.SetTextColor(Color.White); button.BackgroundTintList = ColorStateList.ValueOf(Primary); return button; }
    MaterialButton NavButton(string text, bool selected) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0, TextSize = 14 }; button.SetTypeface(null, TypefaceStyle.Bold); button.SetTextColor(selected ? (_darkTheme ? Color.Rgb(35, 29, 48) : Color.White) : OnSurfaceVariant); button.BackgroundTintList = ColorStateList.ValueOf(selected ? Primary : Color.Transparent); return button; }
    MaterialButton IconButton(string text) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(24), InsetTop = 0, InsetBottom = 0 }; button.SetMinWidth(0); button.SetTextColor(OnSurface); button.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent); return button; }
}
