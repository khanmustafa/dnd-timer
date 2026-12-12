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
using Google.Android.Material.Card;
using Google.Android.Material.DatePicker;
using Google.Android.Material.FloatingActionButton;
using Google.Android.Material.MaterialSwitch;
using Google.Android.Material.TextField;

namespace DndTimer;

[Activity(Label = "Schedules", Exported = false, Theme = "@style/AppTheme")]
public sealed class ScheduleActivity : AppCompatActivity
{
    Palette P = null!;
    UiKit K = null!;
    LinearLayout _list = null!, _setupBanner = null!, _setupItems = null!;
    TextView _count = null!;
    ExtendedFloatingActionButton _fab = null!;
    readonly Handler _handler = new(Looper.MainLooper!);
    Action? _ticker;
    string _lastState = "";
    LinearLayout _pauseCard = null!;
    TextView _pauseTitle = null!, _pauseDetail = null!;
    Android.Widget.Button _pauseButton = null!, _resumeButton = null!;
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

        var bar = K.Column(); bar.SetPadding(K.Dp(20), K.Dp(12), K.Dp(20), K.Dp(8));
        bar.AddView(K.Text("Schedules", 28, P.OnSurface));
        _count = K.Text("", 14, P.OnSurfaceVariant); bar.AddView(_count);
        root.AddView(bar);

        var body = new FrameLayout(this);
        var scroll = new ScrollView(this) { FillViewport = true, VerticalScrollBarEnabled = false };
        var content = K.Column(); content.SetPadding(K.Dp(16), K.Dp(4), K.Dp(16), K.Dp(104));

        // Only shown while something still blocks schedules from running.
        _setupBanner = K.Column(); _setupBanner.Background = K.Rounded(P.ErrorContainer, 24);
        _setupBanner.SetPadding(K.Dp(20), K.Dp(16), K.Dp(20), K.Dp(16));
        _setupBanner.AddView(K.Text("Finish setup so schedules can run", 16, P.OnErrorContainer, UiKit.Medium));
        _setupItems = K.Column(); _setupBanner.AddView(_setupItems);
        var fix = K.Button("Fix now", P.OnErrorContainer, P.ErrorContainer);
        fix.Click += (_, _) => FixNextMissingPermission();
        _setupBanner.AddView(fix, new LinearLayout.LayoutParams(-2, K.Dp(44)) { TopMargin = K.Dp(12) });
        content.AddView(_setupBanner, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = K.Dp(12) });

        // Pause every schedule until a day picked on a calendar.
        _pauseCard = K.Column(); _pauseCard.SetPadding(K.Dp(20), K.Dp(16), K.Dp(20), K.Dp(16));
        _pauseTitle = K.Text("", 16, P.OnSurface, UiKit.Medium); _pauseCard.AddView(_pauseTitle);
        _pauseDetail = K.Text("", 14, P.OnSurfaceVariant);
        _pauseCard.AddView(_pauseDetail, new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(4) });
        var pauseActions = K.Row();
        _pauseButton = K.Tonal("Pause until…", Resource.Drawable.ic_schedule);
        _pauseButton.Click += (_, _) => ShowPauseCalendar();
        pauseActions.AddView(_pauseButton, new LinearLayout.LayoutParams(-2, K.Dp(44)));
        _resumeButton = K.Filled("Resume now");
        _resumeButton.Click += (_, _) =>
        {
            ScheduleManager.ResumeNow(this); Rebuild();
            Toast.MakeText(this, "Schedules are running again", ToastLength.Short)?.Show();
        };
        pauseActions.AddView(_resumeButton, new LinearLayout.LayoutParams(-2, K.Dp(44)) { LeftMargin = K.Dp(8) });
        _pauseCard.AddView(pauseActions, new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(12) });
        content.AddView(_pauseCard, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = K.Dp(12) });

        _list = K.Column(); content.AddView(_list);
        scroll.AddView(content); body.AddView(scroll, new FrameLayout.LayoutParams(-1, -1));

        _fab = new ExtendedFloatingActionButton(this) { Text = "New schedule" };
        _fab.SetAllCaps(false);
        _fab.Icon = K.Icon(Resource.Drawable.ic_add, P.OnPrimaryContainer);
        _fab.IconTint = ColorStateList.ValueOf(P.OnPrimaryContainer);
        _fab.SetTextColor(P.OnPrimaryContainer);
        _fab.BackgroundTintList = ColorStateList.ValueOf(P.PrimaryContainer);
        _fab.Click += (_, _) =>
        {
            if (ScheduleManager.Load(this).Count >= 10) Toast.MakeText(this, "You can have up to 10 schedules", ToastLength.Short)?.Show();
            else ShowEditor(null);
        };
        body.AddView(_fab, new FrameLayout.LayoutParams(-2, -2) { Gravity = GravityFlags.Bottom | GravityFlags.End, RightMargin = K.Dp(16), BottomMargin = K.Dp(16) });
        root.AddView(body, new LinearLayout.LayoutParams(-1, 0, 1));

        root.AddView(K.BottomNav(UiKit.NavSchedules, id => { if (id == UiKit.NavTimer) BackToTimer(); }), new LinearLayout.LayoutParams(-1, -2));
        SetContentView(root);
        _root = root;
        // Swipe right anywhere (except on a switch) to go back to the Timer.
        _swipe = new SwipeNavigator(this, onSwipeLeft: null, onSwipeRight: () => BackToTimer(slide: true));
        // Keep "starts in…" and "On now" current while the screen is open.
        _ticker = () => { RefreshIfChanged(); _handler.PostDelayed(_ticker!, 5000); };
    }

    void RefreshIfChanged()
    {
        var active = DndScheduler.GetRemainingMilliseconds(this) > 0;
        var state = $"{active}|{DateTime.Now:yyyyMMddHHmm}";
        if (state != _lastState) Rebuild();
    }

    protected override void OnPause() { _handler.RemoveCallbacks(_ticker!); base.OnPause(); }

    void BackToTimer(bool slide = false)
    {
        Finish();
#pragma warning disable CA1422
        if (slide) OverridePendingTransition(Resource.Animation.slide_in_left, Resource.Animation.slide_out_right);
        else OverridePendingTransition(0, 0);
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

    void RefreshPause(int scheduleCount)
    {
        _pauseCard.Visibility = scheduleCount > 0 ? ViewStates.Visible : ViewStates.Gone;
        var pausedUntil = ScheduleManager.GetPausedUntil(this);
        if (pausedUntil is DateTime until)
        {
            _pauseCard.Background = K.Rounded(P.SecondaryContainer, 24);
            _pauseTitle.Text = "Schedules paused"; _pauseTitle.SetTextColor(P.OnSecondaryContainer);
            _pauseDetail.Text = $"No schedule runs until they start again {FormatResume(until)}.";
            _pauseDetail.SetTextColor(P.OnSecondaryContainer);
            _pauseButton.Text = "Change date";
            _resumeButton.Visibility = ViewStates.Visible;
        }
        else
        {
            _pauseCard.Background = K.Rounded(P.SurfaceContainer, 24);
            _pauseTitle.Text = "Pause schedules"; _pauseTitle.SetTextColor(P.OnSurface);
            _pauseDetail.Text = "Take a break until a day you pick. Your schedules switch back on by themselves.";
            _pauseDetail.SetTextColor(P.OnSurfaceVariant);
            _pauseButton.Text = "Pause until…";
            _resumeButton.Visibility = ViewStates.Gone;
        }
    }

    void ShowPauseCalendar()
    {
        // The calendar works in UTC midnights; convert to and from local days.
        static long ToPickerMs(DateTime day) => new DateTimeOffset(day.Year, day.Month, day.Day, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        var first = DateTime.Today.AddDays(1);
        var last = DateTime.Today.AddDays(ScheduleManager.MaxPauseDays);
        var current = ScheduleManager.GetPausedUntil(this)?.Date ?? first;
        var validators = new List<CalendarConstraints.IDateValidator>
        {
            DateValidatorPointForward.From(ToPickerMs(first)),
            DateValidatorPointBackward.Before(ToPickerMs(last) + 1),
        };
        var constraints = new CalendarConstraints.Builder()
            .SetStart(ToPickerMs(new DateTime(first.Year, first.Month, 1)))
            .SetEnd(ToPickerMs(new DateTime(last.Year, last.Month, 1)))
            .SetOpenAt(ToPickerMs(current))
            .SetValidator(CompositeDateValidator.AllOf(validators))
            .Build();
        var picker = MaterialDatePicker.Builder.DatePicker()
            .SetTitleText("Start schedules again on")
            .SetSelection(Java.Lang.Long.ValueOf(ToPickerMs(current)))
            .SetCalendarConstraints(constraints)
            .SetPositiveButtonText("Pause")
            .Build();
        picker.AddOnPositiveButtonClickListener(new PickListener(selection =>
        {
            if (selection is not Java.Lang.Long ms) return;
            var picked = DateTimeOffset.FromUnixTimeMilliseconds(ms.LongValue()).UtcDateTime.Date;
            var resumesAt = ScheduleManager.PauseUntil(this, picked);
            Rebuild();
            Toast.MakeText(this, $"Schedules paused. They start again {FormatResume(resumesAt)}.", ToastLength.Long)?.Show();
        }));
        picker.Show(SupportFragmentManager, "pause_until");
    }

    sealed class PickListener(Action<Java.Lang.Object?> onPick) : Java.Lang.Object, IMaterialPickerOnPositiveButtonClickListener
    {
        public void OnPositiveButtonClick(Java.Lang.Object? selection) => onPick(selection);
    }

    static string FormatResume(DateTime resumesAt)
    {
        var when = resumesAt.Date == DateTime.Today.AddDays(1) ? $"tomorrow, {resumesAt:ddd d MMM}" : $"on {resumesAt:dddd, d MMM}";
        return resumesAt.TimeOfDay == TimeSpan.Zero ? when : $"{when} at {resumesAt:h:mm tt}";
    }

    protected override void OnResume()
    {
        base.OnResume();
        ScheduleManager.RescheduleAll(this);
        RefreshReadiness(); Rebuild();
        _handler.RemoveCallbacks(_ticker!); _handler.PostDelayed(_ticker!, 5000);
    }

    void RefreshReadiness()
    {
        _setupItems.RemoveAllViews();
        void Missing(string text)
        {
            var line = K.Text($"•  {text}", 14, P.OnErrorContainer); line.SetPadding(0, K.Dp(6), 0, 0); _setupItems.AddView(line);
        }
        if (!ScheduleManager.HasDndAccess(this)) Missing("Allow sound mode control");
        if (!ScheduleManager.HasNotificationAccess(this)) Missing("Allow notifications");
        if (!ScheduleManager.HasExactAlarmAccess(this)) Missing("Allow alarms & reminders");
        _setupBanner.Visibility = ScheduleManager.IsBackgroundReady(this) ? ViewStates.Gone : ViewStates.Visible;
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

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        RefreshReadiness();
    }

    void Rebuild()
    {
        _lastState = $"{DndScheduler.GetRemainingMilliseconds(this) > 0}|{DateTime.Now:yyyyMMddHHmm}";
        _list.RemoveAllViews();
        var items = ScheduleManager.Load(this).OrderBy(x => x.Hour).ThenBy(x => x.Minute).ToList();
        _count.Text = items.Count == 0 ? "Quiet time that runs by itself" : $"{items.Count(x => x.Enabled)} on · {items.Count} of 10";
        _fab.Visibility = items.Count < 10 ? ViewStates.Visible : ViewStates.Gone;
        RefreshPause(items.Count);
        if (items.Count == 0)
        {
            var empty = K.Column(); empty.SetGravity(GravityFlags.CenterHorizontal); empty.SetPadding(K.Dp(24), K.Dp(64), K.Dp(24), K.Dp(24));
            var icon = new ImageView(this); icon.SetImageDrawable(K.Icon(Resource.Drawable.ic_schedule, P.OnPrimaryContainer));
            icon.SetScaleType(ImageView.ScaleType.Center); icon.Background = K.Rounded(P.PrimaryContainer, 48);
            empty.AddView(icon, new LinearLayout.LayoutParams(K.Dp(96), K.Dp(96)));
            var title = K.Text("No schedules yet", 20, P.OnSurface); title.Gravity = GravityFlags.Center;
            empty.AddView(title, new LinearLayout.LayoutParams(-2, -2) { TopMargin = K.Dp(20) });
            var text = K.Text("Turn on Do Not Disturb or Silent automatically, for bedtime, meetings or focus.", 14, P.OnSurfaceVariant);
            text.Gravity = GravityFlags.Center;
            empty.AddView(text, new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(6) });
            _list.AddView(empty); return;
        }
        foreach (var item in items) _list.AddView(BuildScheduleCard(item), new LinearLayout.LayoutParams(-1, -2) { BottomMargin = K.Dp(10) });
    }

    View BuildScheduleCard(DndSchedule item)
    {
        var runningSince = item.Enabled && DndScheduler.GetRemainingMilliseconds(this) > 0 ? ScheduleManager.GetRunningWindowStart(item) : null;
        var card = new MaterialCardView(this) { Radius = K.Dp(24), CardElevation = 0, Clickable = true, Focusable = true, StrokeWidth = 0 };
        card.SetCardBackgroundColor(runningSince is not null ? P.PrimaryContainer : P.SurfaceContainer);
        card.Click += (_, _) => ShowEditor(item);
        var onCard = runningSince is not null ? P.OnPrimaryContainer : P.OnSurface;
        var onCardVariant = runningSince is not null ? P.OnPrimaryContainer : P.OnSurfaceVariant;

        var row = K.Row(); row.SetPadding(K.Dp(20), K.Dp(16), K.Dp(12), K.Dp(16));
        var text = K.Column(); text.Alpha = item.Enabled ? 1f : .5f;
        var start = DateTime.Today.AddHours(item.Hour).AddMinutes(item.Minute);
        var end = start.AddMinutes(item.DurationMinutes);
        text.AddView(K.Text($"{start:h:mm tt}", 30, onCard));
        text.AddView(K.Text($"until {end:h:mm tt}{(end.Date > start.Date ? " (next day)" : "")} · {FormatDays(item.DaysMask)}", 14, onCardVariant));
        var label = K.Text($"{item.Title} · {(item.Mode == QuietMode.Silent ? "Silent" : "Do Not Disturb")}", 14, onCardVariant, UiKit.Medium);
        K.StartIcon(label, item.Mode == QuietMode.Silent ? Resource.Drawable.ic_vibration : Resource.Drawable.ic_dnd, onCardVariant, 16);
        text.AddView(label, new LinearLayout.LayoutParams(-2, -2) { TopMargin = K.Dp(10) });

        string? status = null;
        if (runningSince is not null) status = "On now";
        else if (item.Enabled)
        {
            var next = ScheduleManager.GetNextOccurrence(this, item);
            status = $"Starts {FormatNextRun(next)} · {FormatIn(next - DateTime.Now)}";
        }
        if (status is not null)
        {
            var statusView = K.Text(status, 13, runningSince is not null ? onCard : P.Primary, UiKit.Medium);
            text.AddView(statusView, new LinearLayout.LayoutParams(-2, -2) { TopMargin = K.Dp(4) });
        }
        row.AddView(text, new LinearLayout.LayoutParams(0, -2, 1));

        var toggle = new MaterialSwitch(this) { Checked = item.Enabled, ContentDescription = $"{item.Title} schedule" };
        toggle.CheckedChange += (_, args) =>
        {
            if (args.IsChecked && !ScheduleManager.IsBackgroundReady(this))
            {
                toggle.Checked = false;
                Toast.MakeText(this, "Finish setup first", ToastLength.Short)?.Show();
                FixNextMissingPermission(); return;
            }
            item.Enabled = args.IsChecked; ScheduleManager.Save(this, item); Rebuild();
        };
        row.AddView(toggle);
        card.AddView(row); return card;
    }

    static string FormatNextRun(DateTime next)
    {
        if (next.Date == DateTime.Today) return $"today {next:h:mm tt}";
        if (next.Date == DateTime.Today.AddDays(1)) return $"tomorrow {next:h:mm tt}";
        if (next.Date < DateTime.Today.AddDays(7)) return $"{next:dddd} {next:h:mm tt}";
        return $"{next:ddd d MMM} {next:h:mm tt}";
    }

    static string FormatIn(TimeSpan span)
    {
        if (span.TotalMinutes < 1) return "in under a minute";
        if (span.TotalHours >= 48) return $"in {(int)Math.Round(span.TotalDays)} days";
        var minutes = (int)Math.Ceiling(span.TotalMinutes);
        return minutes < 60 ? $"in {minutes}m" : minutes % 60 == 0 ? $"in {minutes / 60}h" : $"in {minutes / 60}h {minutes % 60}m";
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

    TextView SectionLabel(string text) => K.Text(text, 14, P.OnSurfaceVariant, UiKit.Medium);

    void ShowEditor(DndSchedule? existing)
    {
        var model = existing is null ? new DndSchedule { Hour = 22, Minute = 0, DurationMinutes = 480 } : new DndSchedule
        { Id = existing.Id, Title = existing.Title, Hour = existing.Hour, Minute = existing.Minute, DurationMinutes = existing.DurationMinutes, Mode = existing.Mode, DaysMask = existing.DaysMask == 0 ? DndSchedule.EveryDay : existing.DaysMask, Enabled = existing.Enabled };
        var dialog = new BottomSheetDialog(this);
        var form = K.Column(); form.SetPadding(K.Dp(24), K.Dp(12), K.Dp(24), K.Dp(28));

        var handle = new View(this); handle.Background = K.Rounded(P.OnSurfaceVariant, 2); handle.Alpha = .4f;
        form.AddView(handle, new LinearLayout.LayoutParams(K.Dp(32), K.Dp(4)) { Gravity = GravityFlags.CenterHorizontal, BottomMargin = K.Dp(20) });
        form.AddView(K.Text(existing is null ? "New schedule" : "Edit schedule", 24, P.OnSurface));

        var titleLayout = new TextInputLayout(this) { Hint = "Name (e.g. Bedtime)" };
        var title = new TextInputEditText(titleLayout.Context) { Text = model.Title == "Quiet time" ? "" : model.Title };
        title.SetFilters([new InputFilterLengthFilter(40)]); title.SetSingleLine(true); titleLayout.AddView(title);
        form.AddView(titleLayout, new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(16) });

        // Mode
        var selectedMode = model.Mode;
        form.AddView(SectionLabel("Mode"), new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(20), BottomMargin = K.Dp(8) });
        form.AddView(K.Segmented([("Do Not Disturb", Resource.Drawable.ic_dnd), ("Silent", Resource.Drawable.ic_vibration)],
            selectedMode == QuietMode.Silent ? 1 : 0, index => selectedMode = index == 0 ? QuietMode.DoNotDisturb : QuietMode.Silent, out _),
            new LinearLayout.LayoutParams(-1, K.Dp(48)));

        // Start time wheels
        form.AddView(SectionLabel("Starts at"), new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(20), BottomMargin = K.Dp(8) });
        var timeRow = K.Row(); timeRow.Background = K.Rounded(P.SurfaceContainerHigh, 24); timeRow.SetPadding(K.Dp(12), 0, K.Dp(12), 0);
        var wheelContext = new ContextThemeWrapper(this, P.Dark ? Resource.Style.DarkTimeWheel : Resource.Style.LightTimeWheel);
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
                    valueText.SetTextColor(P.OnSurface);
                    if (wheel == hourPicker) hourInput = valueText;
                    else if (wheel == minutePicker) minuteInput = valueText;
                }
            timeRow.AddView(wheel, new LinearLayout.LayoutParams(0, K.Dp(140), 1));
        }
        form.AddView(timeRow, new LinearLayout.LayoutParams(-1, K.Dp(140)));

        // Duration: text field, slider and quick picks stay in sync.
        var durationHeader = K.Row();
        durationHeader.AddView(SectionLabel("Lasts"), new LinearLayout.LayoutParams(0, -2, 1));
        var durationInputLayout = new TextInputLayout(this) { Hint = "Duration" };
        var durationInput = new TextInputEditText(durationInputLayout.Context) { Text = DurationText.Format(model.DurationMinutes), InputType = InputTypes.ClassText, Gravity = GravityFlags.Center };
        durationInput.SetSingleLine(true); durationInputLayout.AddView(durationInput);
        durationHeader.AddView(durationInputLayout, new LinearLayout.LayoutParams(K.Dp(120), -2));
        form.AddView(durationHeader, new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(16) });
        var duration = new SeekBar(this) { Max = 1439, Progress = Math.Clamp(model.DurationMinutes, 1, 1440) - 1 };
        duration.ProgressTintList = ColorStateList.ValueOf(P.Primary); duration.ThumbTintList = ColorStateList.ValueOf(P.Primary);
        duration.ProgressBackgroundTintList = ColorStateList.ValueOf(P.SurfaceContainerHigh);
        form.AddView(duration, new LinearLayout.LayoutParams(-1, K.Dp(40)) { TopMargin = K.Dp(4) });
        var chipsScroll = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false }; var chips = K.Row();
        var durationChips = new List<(TextView Chip, int Minutes)>();
        foreach (var minutes in new[] { 30, 60, 120, 480, 600 })
        {
            var chip = K.Chip(DurationText.Format(minutes));
            chip.ContentDescription = $"Last {DurationText.Format(minutes)}";
            chip.Click += (_, _) => duration.Progress = minutes - 1;
            durationChips.Add((chip, minutes)); chips.AddView(chip, new LinearLayout.LayoutParams(-2, K.Dp(36)) { RightMargin = K.Dp(8) });
        }
        void RefreshDurationChips() { foreach (var (chip, minutes) in durationChips) K.SetChip(chip, duration.Progress + 1 == minutes); }
        chipsScroll.AddView(chips); form.AddView(chipsScroll, new LinearLayout.LayoutParams(-1, -2));

        var offTime = K.Text("", 14, P.OnSurfaceVariant); offTime.SetPadding(0, K.Dp(10), 0, 0);
        form.AddView(offTime);
        void RefreshOffTime()
        {
            var shownHour = int.TryParse(hourInput?.Text, out var typedHour) && typedHour is >= 1 and <= 12 ? typedHour : hourPicker.Value;
            var shownMinute = int.TryParse(minuteInput?.Text, out var typedMinute) && typedMinute is >= 0 and <= 59 ? typedMinute : minutePicker.Value;
            var startHour = (shownHour % 12) + (periodPicker.Value == 1 ? 12 : 0);
            var startsAt = DateTime.Today.AddHours(startHour).AddMinutes(shownMinute);
            var endsAt = startsAt.AddMinutes(duration.Progress + 1);
            offTime.Text = $"Sound returns at {endsAt:h:mm tt}{(endsAt.Date > startsAt.Date ? " the next day" : "")}";
        }
        var syncingDuration = false;
        duration.ProgressChanged += (_, args) =>
        {
            if (!syncingDuration) { syncingDuration = true; durationInput.Text = DurationText.Format(args.Progress + 1); syncingDuration = false; }
            durationInputLayout.Error = null; RefreshDurationChips(); RefreshOffTime();
        };
        durationInput.TextChanged += (_, _) =>
        {
            if (!syncingDuration && DurationText.TryParse(durationInput.Text, out var typed))
            { syncingDuration = true; duration.Progress = Math.Clamp(typed, 1, 1440) - 1; syncingDuration = false; }
        };
        durationInput.FocusChange += (_, args) => { if (!args.HasFocus) durationInput.Text = DurationText.Format(duration.Progress + 1); };
        hourPicker.ValueChanged += (_, _) => RefreshOffTime(); minutePicker.ValueChanged += (_, _) => RefreshOffTime(); periodPicker.ValueChanged += (_, _) => RefreshOffTime();
        if (hourInput is not null) hourInput.TextChanged += (_, _) => RefreshOffTime();
        if (minuteInput is not null) minuteInput.TextChanged += (_, _) => RefreshOffTime();
        RefreshDurationChips(); RefreshOffTime();

        // Repeat days
        form.AddView(SectionLabel("Repeat"), new LinearLayout.LayoutParams(-1, -2) { TopMargin = K.Dp(20), BottomMargin = K.Dp(8) });
        var daysRow = K.Row(); var selectedDays = model.DaysMask == 0 ? DndSchedule.EveryDay : model.DaysMask;
        string[] dayNames = ["S", "M", "T", "W", "T", "F", "S"];
        var dayViews = new List<TextView>();
        void RefreshDays()
        {
            for (var day = 0; day < dayViews.Count; day++)
            {
                var on = (selectedDays & (1 << day)) != 0;
                dayViews[day].Background = on ? K.Rounded(P.Primary, 20) : K.Rounded(Color.Transparent, 20, P.OutlineVariant);
                dayViews[day].SetTextColor(on ? P.OnPrimary : P.OnSurfaceVariant);
                dayViews[day].ContentDescription = $"{new DateTime(2023, 1, 1).AddDays(day):dddd}, {(on ? "selected" : "not selected")}";
            }
        }
        for (var day = 0; day < 7; day++)
        {
            var dayIndex = day;
            var view = K.Text(dayNames[day], 14, P.OnSurfaceVariant, UiKit.Medium);
            view.Gravity = GravityFlags.Center; view.Clickable = true; view.Focusable = true;
            view.Click += (_, _) =>
            {
                var bit = 1 << dayIndex;
                if (selectedDays == bit) { Toast.MakeText(this, "Pick at least one day", ToastLength.Short)?.Show(); return; }
                selectedDays ^= bit; RefreshDays();
            };
            dayViews.Add(view);
            daysRow.AddView(view, new LinearLayout.LayoutParams(K.Dp(40), K.Dp(40)));
            if (day < 6) daysRow.AddView(new View(this), new LinearLayout.LayoutParams(0, 1, 1));
        }
        RefreshDays(); form.AddView(daysRow, new LinearLayout.LayoutParams(-1, -2));

        var save = K.Filled("Save");
        save.Click += (_, _) =>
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
                durationInputLayout.Error = "1m–24h"; durationInput.RequestFocus(); return;
            }
            model.Title = string.IsNullOrWhiteSpace(title.Text) ? "Quiet time" : title.Text.Trim();
            model.Hour = (enteredHour % 12) + (periodPicker.Value == 1 ? 12 : 0); model.Minute = enteredMinute;
            model.DurationMinutes = enteredDuration; model.Mode = selectedMode; model.DaysMask = selectedDays;
            if (existing is null) model.Enabled = ScheduleManager.IsBackgroundReady(this);
            ScheduleManager.Save(this, model); dialog.Dismiss(); RefreshReadiness(); Rebuild();
            if (!ScheduleManager.IsBackgroundReady(this))
            {
                Toast.MakeText(this, "Saved as paused. Finish setup to turn it on.", ToastLength.Long)?.Show(); FixNextMissingPermission();
            }
        };
        form.AddView(save, new LinearLayout.LayoutParams(-1, K.Dp(56)) { TopMargin = K.Dp(28) });
        if (existing is not null)
        {
            var delete = K.Button("Delete", Color.Transparent, P.Error);
            delete.Click += (_, _) =>
            {
                new AndroidX.AppCompat.App.AlertDialog.Builder(this)
                    .SetTitle("Delete this schedule?")
                    .SetMessage($"{existing.Title} will no longer run automatically.")
                    .SetNegativeButton("Keep", (_, _) => { })
                    .SetPositiveButton("Delete", (_, _) => { ScheduleManager.Delete(this, existing.Id); dialog.Dismiss(); Rebuild(); })
                    .Show();
            };
            form.AddView(delete, new LinearLayout.LayoutParams(-1, K.Dp(48)) { TopMargin = K.Dp(8) });
        }

        var scroll = new ScrollView(this) { FillViewport = true, VerticalScrollBarEnabled = false };
        scroll.AddView(form); dialog.SetContentView(scroll); dialog.Show();
        var sheet = dialog.FindViewById<FrameLayout>(Resource.Id.design_bottom_sheet);
        if (sheet is not null)
        {
            sheet.Background = K.Rounded(P.SurfaceContainer, 28);
            var behavior = BottomSheetBehavior.From(sheet); behavior.State = BottomSheetBehavior.StateExpanded; behavior.SkipCollapsed = true;
        }
    }
}
