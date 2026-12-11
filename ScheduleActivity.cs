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
    Color OnPrimary => _darkTheme ? Color.Rgb(35, 29, 48) : Color.White;
    Color Outline => _darkTheme ? Color.Rgb(73, 69, 79) : Color.Rgb(231, 228, 238);
    Color SuccessContainer => _darkTheme ? Color.Rgb(28, 66, 52) : Color.Rgb(221, 245, 235);
    Color PrimaryContainer => _darkTheme ? Color.Rgb(58, 49, 80) : Color.Rgb(235, 229, 255);
    Color Success => _darkTheme ? Color.Rgb(143, 220, 185) : Color.Rgb(36, 122, 82);
    Color Warning => _darkTheme ? Color.Rgb(255, 184, 108) : Color.Rgb(139, 80, 0);
    LinearLayout _list = null!, _readinessItems = null!;
    TextView _count = null!, _readinessTitle = null!;
    MaterialButton _fixSetup = null!, _addButton = null!;
    MaterialCardView _readinessCard = null!;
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

        var readinessCard = Card(PrimaryContainer); _readinessCard = readinessCard;
        var readinessContent = Column(); readinessContent.SetPadding(Dp(16), Dp(15), Dp(16), Dp(12));
        _readinessTitle = Text("Background setup", 16, Primary, true); readinessContent.AddView(_readinessTitle);
        _readinessItems = Column(); readinessContent.AddView(_readinessItems);
        _fixSetup = new MaterialButton(this) { Text = "Fix setup", CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0 };
        _fixSetup.SetTextColor(OnPrimary); _fixSetup.BackgroundTintList = ColorStateList.ValueOf(Primary);
        _fixSetup.Click += (_, _) => FixNextMissingPermission(); readinessContent.AddView(_fixSetup, new LinearLayout.LayoutParams(-2, Dp(42)) { TopMargin = Dp(10) });
        readinessCard.AddView(readinessContent); root.AddView(readinessCard, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(14) });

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
        var scroll = new ScrollView(this) { FillViewport = true }; scroll.AddView(root); SetContentView(scroll);
    }

    protected override void OnResume()
    {
        base.OnResume();
        ScheduleManager.RescheduleAll(this);
        RefreshReadiness(); Rebuild();
    }

    void RefreshReadiness()
    {
        _readinessItems.RemoveAllViews();
        AddReadiness("Sound mode control", ScheduleManager.HasDndAccess(this));
        AddReadiness("Notifications allowed", ScheduleManager.HasNotificationAccess(this));
        AddReadiness("Exact alarms allowed", ScheduleManager.HasExactAlarmAccess(this));
        var ready = ScheduleManager.IsBackgroundReady(this);
        _readinessTitle.Text = ready ? "✓  Ready for automatic schedules" : "Background setup required";
        _readinessTitle.SetTextColor(ready ? Success : Primary);
        _readinessItems.Visibility = ready ? ViewStates.Gone : ViewStates.Visible;
        _readinessCard.SetCardBackgroundColor(ready ? SuccessContainer : PrimaryContainer);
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
            var empty = Column(); empty.SetGravity(GravityFlags.CenterHorizontal); empty.SetPadding(Dp(16), Dp(36), Dp(16), Dp(28));
            var moon = Text("☾", 34, Primary, true); moon.Gravity = GravityFlags.Center; moon.Background = Rounded(PrimaryContainer, 36);
            empty.AddView(moon, new LinearLayout.LayoutParams(Dp(72), Dp(72)));
            var emptyTitle = Text("No schedules yet", 17, OnSurface, true); emptyTitle.Gravity = GravityFlags.Center;
            empty.AddView(emptyTitle, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(14) });
            var emptyBody = Text("Create a quiet-time routine for nights, meetings or focus hours.", 13, OnSurfaceVariant); emptyBody.Gravity = GravityFlags.Center;
            empty.AddView(emptyBody, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(4) });
            _list.AddView(empty); return;
        }
        foreach (var item in items) _list.AddView(BuildScheduleCard(item), new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });
    }

    View BuildScheduleCard(DndSchedule item)
    {
        var runningSince = item.Enabled && DndScheduler.GetRemainingMilliseconds(this) > 0 ? ScheduleManager.GetRunningWindowStart(item) : null;
        var card = Card(SurfaceContainer); card.Clickable = true; card.Focusable = true; card.Click += (_, _) => ShowEditor(item);
        if (runningSince is not null) { card.StrokeWidth = Dp(2); card.SetStrokeColor(ColorStateList.ValueOf(Success)); }
        var content = Column(); content.SetPadding(Dp(16), Dp(14), Dp(12), Dp(14));
        content.Alpha = item.Enabled ? 1f : .6f;

        var top = Row(); var details = Column();
        var titleRow = Row();
        titleRow.AddView(Text(item.Title, 16, OnSurface, true), new LinearLayout.LayoutParams(-2, -2) { RightMargin = Dp(8) });
        var modeChip = Text(item.Mode == QuietMode.Silent ? "📳 Silent" : "🌙 DND", 11, Primary, true);
        modeChip.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2)); modeChip.Background = Rounded(PrimaryContainer, 10);
        titleRow.AddView(modeChip); details.AddView(titleRow);
        var start = DateTime.Today.AddHours(item.Hour).AddMinutes(item.Minute); var end = start.AddMinutes(item.DurationMinutes);
        var range = Text($"{start:h:mm tt}  →  {end:h:mm tt}{(end.Date > start.Date ? " +1" : "")}", 22, OnSurface, true);
        details.AddView(range, new LinearLayout.LayoutParams(-2, -2) { TopMargin = Dp(4) });
        details.AddView(Text($"{FormatDuration(item.DurationMinutes)} · {FormatDays(item.DaysMask)}", 12, OnSurfaceVariant));
        top.AddView(details, new LinearLayout.LayoutParams(0, -2, 1));
        var toggle = new Switch(this) { Checked = item.Enabled, ContentDescription = $"Enable {item.Title}" };
        toggle.ThumbTintList = ColorStateList.ValueOf(item.Enabled ? Primary : OnSurfaceVariant);
        toggle.TrackTintList = ColorStateList.ValueOf(item.Enabled ? PrimaryContainer : Outline);
        toggle.CheckedChange += (_, args) =>
        {
            if (args.IsChecked && !ScheduleManager.IsBackgroundReady(this))
            {
                toggle.Checked = false; Toast.MakeText(this, "Complete background setup before enabling schedules", ToastLength.Long)?.Show(); FixNextMissingPermission(); return;
            }
            item.Enabled = args.IsChecked; ScheduleManager.Save(this, item); Rebuild();
        };
        top.AddView(toggle); content.AddView(top);

        // Weekday dots: filled for days the schedule runs.
        var daysRow = Row(); string[] letters = ["S", "M", "T", "W", "T", "F", "S"];
        var mask = item.DaysMask == 0 ? DndSchedule.EveryDay : item.DaysMask;
        for (var day = 0; day < 7; day++)
        {
            var on = (mask & (1 << day)) != 0;
            var dot = Text(letters[day], 11, on ? OnPrimary : OnSurfaceVariant, true); dot.Gravity = GravityFlags.Center;
            dot.Background = Rounded(on ? Primary : Surface, 13);
            daysRow.AddView(dot, new LinearLayout.LayoutParams(Dp(26), Dp(26)) { RightMargin = Dp(5) });
        }
        content.AddView(daysRow, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(10) });

        string status; Color statusColor;
        if (runningSince is not null) { status = $"●  Active now · ends {runningSince.Value.AddMinutes(item.DurationMinutes):h:mm tt}"; statusColor = Success; }
        else if (item.Enabled)
        {
            var next = ScheduleManager.GetNextOccurrence(item);
            status = $"◷  Starts {FormatNextRun(next)} · {FormatIn(next - DateTime.Now)}"; statusColor = Success;
        }
        else { status = "Paused"; statusColor = OnSurfaceVariant; }
        var nextLabel = Text(status, 12, statusColor, true); nextLabel.SetPadding(0, Dp(10), 0, 0); content.AddView(nextLabel);
        card.AddView(content); return card;
    }

    static string FormatIn(TimeSpan span)
    {
        if (span.TotalMinutes < 1) return "in under a minute";
        var minutes = (int)Math.Ceiling(span.TotalMinutes);
        return minutes < 60 ? $"in {minutes}m" : minutes % 60 == 0 ? $"in {minutes / 60}h" : $"in {minutes / 60}h {minutes % 60}m";
    }

    string FormatNextRun(DateTime next)
    {
        if (next.Date == DateTime.Today) return $"today at {next:h:mm tt}";
        if (next.Date == DateTime.Today.AddDays(1)) return $"tomorrow at {next:h:mm tt}";
        return $"{next:dddd} at {next:h:mm tt}";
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
        var handle = new View(this); handle.Background = Rounded(Color.Rgb(121, 116, 126), 2);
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
        duration.ProgressBackgroundTintList = ColorStateList.ValueOf(Outline);
        form.AddView(duration, new LinearLayout.LayoutParams(-1, Dp(40)) { TopMargin = Dp(4) });
        var chipsScroll = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false }; var chips = Row();
        var durationChips = new List<(TextView Chip, int Minutes)>();
        void RefreshDurationChips()
        {
            foreach (var (chip, minutes) in durationChips)
            {
                var selected = duration.Progress + 1 == minutes;
                chip.Background = Rounded(selected ? Primary : PrimaryContainer, 17); chip.SetTextColor(selected ? OnPrimary : Primary);
            }
        }
        foreach (var minutes in new[] { 30, 60, 120, 240, 480, 600 })
        {
            var chip = Text(DurationText.Format(minutes), 13, Primary, true); chip.Gravity = GravityFlags.Center;
            chip.SetPadding(Dp(14), 0, Dp(14), 0); chip.Clickable = true; chip.Focusable = true;
            chip.ContentDescription = $"Set duration to {DurationText.Format(minutes)}";
            chip.Click += (_, _) => duration.Progress = minutes - 1;
            durationChips.Add((chip, minutes)); chips.AddView(chip, new LinearLayout.LayoutParams(-2, Dp(34)) { RightMargin = Dp(8) });
        }
        chipsScroll.AddView(chips); form.AddView(chipsScroll, new LinearLayout.LayoutParams(-1, -2) { TopMargin = Dp(2) });
        duration.ProgressChanged += (_, _) => RefreshDurationChips(); RefreshDurationChips();
        var offTimeRow = Row(); offTimeRow.SetPadding(Dp(14), Dp(12), Dp(14), Dp(12)); offTimeRow.Background = Rounded(SuccessContainer, 16);
        offTimeRow.AddView(Text("Sound returns at", 14, OnSurfaceVariant, true), new LinearLayout.LayoutParams(0, -2, 1));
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
                dayButtons[day].SetTextColor(selected ? OnPrimary : OnSurfaceVariant);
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
            var delete = new MaterialButton(this) { Text = "Delete schedule" }; delete.SetTextColor(_darkTheme ? Color.Rgb(255, 180, 171) : Color.Rgb(179, 38, 30)); delete.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent);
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
    MaterialButton FilledButton(string text) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(18), InsetTop = 0, InsetBottom = 0 }; button.SetTextColor(OnPrimary); button.SetTypeface(null, TypefaceStyle.Bold); button.BackgroundTintList = ColorStateList.ValueOf(Primary); return button; }
    GradientDrawable Rounded(Color color, int radius) { var drawable = new GradientDrawable(); drawable.SetColor(color); drawable.SetCornerRadius(Dp(radius)); return drawable; }
    MaterialButton NavButton(string text, bool selected) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(22), InsetTop = 0, InsetBottom = 0, TextSize = 14 }; button.SetTypeface(null, TypefaceStyle.Bold); button.SetTextColor(selected ? OnPrimary : OnSurfaceVariant); button.BackgroundTintList = ColorStateList.ValueOf(selected ? Primary : Color.Transparent); return button; }
    MaterialButton IconButton(string text) { var button = new MaterialButton(this) { Text = text, CornerRadius = Dp(24), InsetTop = 0, InsetBottom = 0 }; button.SetMinWidth(0); button.SetTextColor(OnSurface); button.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent); return button; }
}
