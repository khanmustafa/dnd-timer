using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Util;

namespace DndTimer;

public sealed class DndSchedule
{
    public const int EveryDay = 0b1111111;
    public int Id { get; set; }
    public string Title { get; set; } = "Quiet time";
    public int Hour { get; set; }
    public int Minute { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public QuietMode Mode { get; set; } = QuietMode.DoNotDisturb;
    // Sunday is bit 0, Monday bit 1, ... Saturday bit 6.
    public int DaysMask { get; set; } = EveryDay;
    public bool Enabled { get; set; } = true;
}

public static class ScheduleManager
{
    const string PreferencesName = "dnd_schedules";
    const string SchedulesKey = "items";
    const string NextIdKey = "next_id";
    const string ExpectedTriggerKey = "expected_trigger_ms";
    const string PausedUntilKey = "paused_until_ms";
    public const int MaxPauseDays = 365;
    const int RequestCodeBase = 5000;

    public static List<DndSchedule> Load(Context context)
    {
        var json = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(SchedulesKey, "[]") ?? "[]";
        try { return JsonSerializer.Deserialize<List<DndSchedule>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    public static bool Save(Context context, DndSchedule schedule)
    {
        var items = Load(context);
        if (schedule.Id == 0)
        {
            if (items.Count >= 10) return false;
            var prefs = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
            schedule.Id = prefs.GetInt(NextIdKey, 1);
            prefs.Edit()!.PutInt(NextIdKey, schedule.Id + 1)!.Apply();
            items.Add(schedule);
        }
        else
        {
            var index = items.FindIndex(x => x.Id == schedule.Id);
            if (index < 0) return false;
            items[index] = schedule;
        }

        Persist(context, items);
        if (schedule.Enabled) ScheduleNext(context, schedule);
        else CancelAlarm(context, schedule.Id);
        return true;
    }

    public static void Delete(Context context, int id)
    {
        var items = Load(context);
        items.RemoveAll(x => x.Id == id);
        Persist(context, items);
        CancelAlarm(context, id);
    }

    public static void RescheduleAll(Context context)
    {
        foreach (var schedule in Load(context))
        {
            CancelAlarm(context, schedule.Id);
            if (schedule.Enabled) ScheduleNext(context, schedule);
        }
    }

    /// <summary>When all schedules are paused, the local time they start again; otherwise null.</summary>
    public static DateTime? GetPausedUntil(Context context)
    {
        var pausedUntil = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.GetLong(PausedUntilKey, 0);
        if (pausedUntil <= 0) return null;
        var resumesAt = DateTimeOffset.FromUnixTimeMilliseconds(pausedUntil).LocalDateTime;
        return resumesAt > DateTime.Now ? resumesAt : null;
    }

    public static bool IsPaused(Context context) => GetPausedUntil(context) is not null;

    /// <summary>
    /// The moment a pause of this many days ends. Today counts as the first day, so
    /// schedules start again at midnight at the start of the day after the last paused day.
    /// </summary>
    public static DateTime GetPauseEnd(int days) => DateTime.Today.AddDays(Math.Clamp(days, 1, MaxPauseDays));

    /// <summary>Pauses every schedule for the given number of days, then they run again by themselves.</summary>
    public static DateTime PauseForDays(Context context, int days)
    {
        var resumesAt = GetPauseEnd(days);
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .Edit()!.PutLong(PausedUntilKey, new DateTimeOffset(resumesAt).ToUnixTimeMilliseconds())!.Apply();
        RescheduleAll(context);
        return resumesAt;
    }

    public static void ResumeNow(Context context)
    {
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!.Remove(PausedUntilKey)!.Apply();
        RescheduleAll(context);
    }

    public static void ScheduleNext(Context context, DndSchedule schedule)
    {
        var next = GetNextOccurrence(context, schedule);
        var triggerAt = new DateTimeOffset(next).ToUnixTimeMilliseconds();
        var alarmManager = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var pendingIntent = CreatePendingIntent(context, schedule.Id, triggerAt);
        if (Build.VERSION.SdkInt < BuildVersionCodes.S || alarmManager.CanScheduleExactAlarms())
            alarmManager.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, triggerAt, pendingIntent);
        else
            alarmManager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, triggerAt, pendingIntent);
    }

    public static DndSchedule? Find(Context context, int id) => Load(context).FirstOrDefault(x => x.Id == id);

    /// <summary>The next run of a schedule, skipping any days while all schedules are paused.</summary>
    public static DateTime GetNextOccurrence(Context context, DndSchedule schedule) =>
        GetNextOccurrence(schedule, GetPausedUntil(context));

    public static DateTime GetNextOccurrence(DndSchedule schedule, DateTime? pausedUntil = null)
    {
        var now = DateTime.Now;
        var paused = pausedUntil is { } resumesAt && resumesAt > now;
        var from = paused ? pausedUntil!.Value : now;
        var daysMask = schedule.DaysMask == 0 ? DndSchedule.EveryDay : schedule.DaysMask;
        for (var daysAhead = 0; daysAhead <= 7; daysAhead++)
        {
            var date = from.Date.AddDays(daysAhead);
            var dayBit = 1 << (int)date.DayOfWeek;
            if ((daysMask & dayBit) == 0) continue;
            var candidate = date.AddHours(schedule.Hour).AddMinutes(schedule.Minute);
            // A schedule that starts exactly when a pause ends still runs.
            if (paused ? candidate >= from : candidate > now.AddSeconds(2)) return candidate;
        }

        // At least one weekday is always selected by the editor. This fallback also
        // keeps malformed legacy data safe instead of silently dropping its alarm.
        return from.Date.AddDays(1).AddHours(schedule.Hour).AddMinutes(schedule.Minute);
    }

    public static bool HasDndAccess(Context context) =>
        ((NotificationManager)context.GetSystemService(Context.NotificationService)!).IsNotificationPolicyAccessGranted;

    public static bool HasNotificationAccess(Context context) =>
        Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu ||
        context.CheckSelfPermission(Android.Manifest.Permission.PostNotifications) == Permission.Granted;

    public static bool HasExactAlarmAccess(Context context) =>
        Build.VERSION.SdkInt < BuildVersionCodes.S ||
        ((AlarmManager)context.GetSystemService(Context.AlarmService)!).CanScheduleExactAlarms();

    public static bool IsBackgroundReady(Context context) =>
        HasDndAccess(context) && HasNotificationAccess(context) && HasExactAlarmAccess(context);

    static void Persist(Context context, List<DndSchedule> schedules)
    {
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .Edit()!.PutString(SchedulesKey, JsonSerializer.Serialize(schedules))!.Apply();
    }

    static void CancelAlarm(Context context, int id)
    {
        var manager = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        manager.Cancel(CreatePendingIntent(context, id, 0));
    }

    static PendingIntent CreatePendingIntent(Context context, int id, long expectedTrigger)
    {
        var intent = new Intent(context, typeof(ScheduleTriggerReceiver));
        intent.PutExtra("schedule_id", id);
        intent.PutExtra(ExpectedTriggerKey, expectedTrigger);
        return PendingIntent.GetBroadcast(context, RequestCodeBase + id, intent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }

    internal static bool IsDue(Intent? intent, DndSchedule schedule)
    {
        var now = DateTimeOffset.Now;
        var expectedTrigger = intent?.GetLongExtra(ExpectedTriggerKey, 0) ?? 0;
        if (expectedTrigger > 0)
            return now.ToUnixTimeMilliseconds() >= expectedTrigger;

        // Compatibility guard for an alarm created by an older app version.
        var daysMask = schedule.DaysMask == 0 ? DndSchedule.EveryDay : schedule.DaysMask;
        var daySelected = (daysMask & (1 << (int)now.DayOfWeek)) != 0;
        var scheduledToday = now.Date.AddHours(schedule.Hour).AddMinutes(schedule.Minute);
        return daySelected && now.LocalDateTime >= scheduledToday;
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class ScheduleTriggerReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null) return;
        var schedule = ScheduleManager.Find(context, intent?.GetIntExtra("schedule_id", 0) ?? 0);
        if (schedule is null || !schedule.Enabled) return;
        try
        {
            if (ScheduleManager.IsPaused(context))
            {
                Log.Info("DndTimer", $"Schedule '{schedule.Title}' skipped because schedules are paused.");
                return;
            }
            if (!ScheduleManager.IsDue(intent, schedule))
            {
                Log.Warn("DndTimer", $"Early schedule delivery rejected for '{schedule.Title}' at {DateTimeOffset.Now:O}.");
                return;
            }
            if (!ScheduleManager.IsBackgroundReady(context))
            {
                Log.Warn("DndTimer", $"Schedule '{schedule.Title}' skipped because background setup is incomplete.");
                return;
            }
            if (!DndScheduler.Start(context, schedule.DurationMinutes, schedule.Title, schedule.Mode))
                Log.Warn("DndTimer", $"Schedule '{schedule.Title}' could not activate {schedule.Mode}.");
        }
        catch (Exception exception)
        {
            Log.Error("DndTimer", $"Schedule '{schedule.Title}' failed: {exception}");
        }
        finally { ScheduleManager.ScheduleNext(context, schedule); }
    }
}

[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter(["android.app.action.SCHEDULE_EXACT_ALARM_PERMISSION_STATE_CHANGED"])]
public sealed class ExactAlarmPermissionReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null && ScheduleManager.HasExactAlarmAccess(context))
            ScheduleManager.RescheduleAll(context);
    }
}
