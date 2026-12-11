using Android.App;
using Android.Content;
using Android.Media;
using Android.OS;
using AudioStream = Android.Media.Stream;

namespace DndTimer;

public enum QuietMode
{
    DoNotDisturb = 0,
    Silent = 1
}

public static class DndScheduler
{
    const string PreferencesName = "dnd_timer_state";
    const string EndTimeKey = "end_time_unix_ms";
    const string PreviousFilterKey = "previous_filter";
    const string PreviousRingerModeKey = "previous_ringer_mode";
    const string PreviousRingMutedKey = "previous_ring_muted";
    const string PreviousNotificationMutedKey = "previous_notification_muted";
    const string ActiveModeKey = "active_mode";
    const string ActiveTitleKey = "active_title";
    const string SessionStartKey = "session_start_unix_ms";
    const int AlarmRequestCode = 2401;
    const int CancelRequestCode = 2402;
    internal const int NotificationId = 2403;
    const string NotificationChannelId = "active_dnd_timer";

    /// <param name="scheduledStartUnixMs">
    /// For schedules: the exact planned start. The session then ends at start + duration even if
    /// Android delivered the alarm a little late, so the off time always matches the schedule.
    /// </param>
    public static bool Start(Context context, int minutes, string? title = null, QuietMode mode = QuietMode.DoNotDisturb,
        long scheduledStartUnixMs = 0)
    {
        var manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        if (!manager.IsNotificationPolicyAccessGranted)
        {
            Android.Util.Log.Warn("DndTimer", "DND activation skipped because notification policy access is missing.");
            return false;
        }
        var preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var previousEnd = preferences.GetLong(EndTimeKey, 0);
        var requestedEnd = scheduledStartUnixMs > 0
            ? scheduledStartUnixMs + minutes * 60_000L
            : now + minutes * 60_000L;
        if (requestedEnd <= now)
        {
            Android.Util.Log.Warn("DndTimer", "Session skipped because its end time has already passed.");
            return false;
        }
        var alreadyActive = previousEnd > now;
        var previousMode = (QuietMode)preferences.GetInt(ActiveModeKey, (int)QuietMode.DoNotDisturb);
        if (alreadyActive && previousMode != mode)
        {
            Cancel(context, restoreDnd: true);
            preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
            previousEnd = 0;
            alreadyActive = false;
        }
        if (!alreadyActive) Cancel(context, restoreDnd: false);

        preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
        var editor = preferences.Edit()!;
        if (!alreadyActive)
        {
            editor.PutInt(PreviousFilterKey, (int)manager.CurrentInterruptionFilter);
            var audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
            editor.PutInt(PreviousRingerModeKey, (int)audio.RingerMode);
            editor.PutBoolean(PreviousRingMutedKey, audio.IsStreamMute(AudioStream.Ring));
            editor.PutBoolean(PreviousNotificationMutedKey, audio.IsStreamMute(AudioStream.Notification));
            editor.PutLong(SessionStartKey, now);
        }
        editor.PutInt(ActiveModeKey, (int)mode);
        var effectiveEnd = Math.Max(previousEnd, requestedEnd);
        editor.PutLong(EndTimeKey, effectiveEnd);
        if (!string.IsNullOrWhiteSpace(title) && requestedEnd >= previousEnd) editor.PutString(ActiveTitleKey, title);
        else if (!alreadyActive) editor.PutString(ActiveTitleKey, "Quiet time");
        editor.Apply();

        if (!ApplyMode(context, mode))
        {
            Cancel(context, restoreDnd: true);
            return false;
        }
        Schedule(context, TimeSpan.FromMilliseconds(effectiveEnd - now));
        StartCountdownService(context);
        return true;
    }

    public static void Cancel(Context context, bool restoreDnd)
    {
        var alarmManager = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        alarmManager.Cancel(CreatePendingIntent(context));

        var notificationManager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        notificationManager.Cancel(NotificationId);
        context.StopService(new Intent(context, typeof(DndCountdownService)));

        var preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
        if (restoreDnd)
        {
            var manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
            if (manager.IsNotificationPolicyAccessGranted)
            {
                // Android 15+ deactivates this app's implicit DND rule when ALL is set.
                var filter = Build.VERSION.SdkInt >= BuildVersionCodes.VanillaIceCream
                    ? InterruptionFilter.All
                    : (InterruptionFilter)preferences.GetInt(PreviousFilterKey, (int)InterruptionFilter.All);
                manager.SetInterruptionFilter(filter);
            }
            var audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
            if (!preferences.GetBoolean(PreviousRingMutedKey, false))
                audio.AdjustStreamVolume(AudioStream.Ring, Adjust.Unmute, VolumeNotificationFlags.RemoveSoundAndVibrate);
            if (!preferences.GetBoolean(PreviousNotificationMutedKey, false))
                audio.AdjustStreamVolume(AudioStream.Notification, Adjust.Unmute, VolumeNotificationFlags.RemoveSoundAndVibrate);
            audio.RingerMode = (RingerMode)preferences.GetInt(PreviousRingerModeKey, (int)RingerMode.Normal);
        }

        preferences.Edit()!.Remove(EndTimeKey)!.Remove(PreviousFilterKey)!.Remove(PreviousRingerModeKey)!
            .Remove(PreviousRingMutedKey)!.Remove(PreviousNotificationMutedKey)!
            .Remove(ActiveModeKey)!.Remove(ActiveTitleKey)!.Remove(SessionStartKey)!.Apply();
    }

    public static long GetRemainingMilliseconds(Context context)
    {
        var end = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetLong(EndTimeKey, 0);
        return Math.Max(0, end - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    /// <summary>True only while this app has a saved quiet session (active or awaiting restore).</summary>
    public static bool HasSession(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Contains(EndTimeKey);

    public static long GetEndUnixMilliseconds(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.GetLong(EndTimeKey, 0);

    /// <summary>Total length of the running session, used to draw the progress ring.</summary>
    public static long GetSessionLengthMilliseconds(Context context)
    {
        var preferences = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!;
        var end = preferences.GetLong(EndTimeKey, 0);
        var start = preferences.GetLong(SessionStartKey, 0);
        return start > 0 && end > start ? end - start : GetRemainingMilliseconds(context);
    }

    public static string GetActiveTitle(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(ActiveTitleKey, "Quiet time") ?? "Quiet time";

    public static QuietMode GetActiveMode(Context context) => (QuietMode)context
        .GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
        .GetInt(ActiveModeKey, (int)QuietMode.DoNotDisturb);

    public static void ResumeAfterBoot(Context context)
    {
        // Boot and clock-change broadcasts arrive even when no session exists. Restoring then would
        // overwrite a DND or vibrate mode that the user set by hand, so only act on our own session.
        if (!HasSession(context)) return;
        var remaining = GetRemainingMilliseconds(context);
        if (remaining <= 0) Cancel(context, restoreDnd: true);
        else
        {
            ApplyMode(context, GetActiveMode(context));
            var delay = TimeSpan.FromMilliseconds(remaining);
            Schedule(context, delay);
            StartCountdownService(context);
        }
    }

    static bool ApplyMode(Context context, QuietMode mode)
    {
        try
        {
            if (mode == QuietMode.Silent)
            {
                // Android couples RINGER_MODE_SILENT to DND on some devices. Vibrate
                // changes the visible phone sound mode without enabling DND or muting alarms.
                var audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
                audio.RingerMode = RingerMode.Vibrate;
                ((NotificationManager)context.GetSystemService(Context.NotificationService)!)
                    .SetInterruptionFilter(InterruptionFilter.All);
            }
            else
                ((NotificationManager)context.GetSystemService(Context.NotificationService)!).SetInterruptionFilter(InterruptionFilter.None);
            return true;
        }
        catch (Exception exception)
        {
            Android.Util.Log.Error("DndTimer", $"Could not activate {mode}: {exception}");
            return false;
        }
    }

    static void Schedule(Context context, TimeSpan delay)
    {
        var alarmManager = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var triggerAt = SystemClock.ElapsedRealtime() + (long)delay.TotalMilliseconds;
        if (Build.VERSION.SdkInt < BuildVersionCodes.S || alarmManager.CanScheduleExactAlarms())
            alarmManager.SetExactAndAllowWhileIdle(AlarmType.ElapsedRealtimeWakeup, triggerAt, CreatePendingIntent(context));
        else
            alarmManager.SetAndAllowWhileIdle(AlarmType.ElapsedRealtimeWakeup, triggerAt, CreatePendingIntent(context));
    }

    static PendingIntent CreatePendingIntent(Context context)
    {
        var intent = new Intent(context, typeof(DndExpiryReceiver));
        return PendingIntent.GetBroadcast(context, AlarmRequestCode, intent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }

    static void StartCountdownService(Context context)
    {
        var intent = new Intent(context, typeof(DndCountdownService));
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O) context.StartForegroundService(intent);
        else context.StartService(intent);
    }

    internal static Notification BuildNotification(Context context, TimeSpan remaining)
    {
        var manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        var activeTitle = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(ActiveTitleKey, "Quiet time") ?? "Quiet time";
        var activeMode = GetActiveMode(context);
        var modeName = activeMode == QuietMode.Silent ? "Silent" : "DND";
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channel = new NotificationChannel(
                NotificationChannelId,
                "Active quiet timer",
                NotificationImportance.Low)
            {
                Description = "Shows the remaining quiet-mode time"
            };
            channel.SetSound(null, null);
            manager.CreateNotificationChannel(channel);
        }

        var openIntent = new Intent(context, typeof(MainActivity));
        openIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var openPendingIntent = PendingIntent.GetActivity(context, 0, openIntent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var cancelIntent = new Intent(context, typeof(DndCancelReceiver));
        var cancelPendingIntent = PendingIntent.GetBroadcast(context, CancelRequestCode, cancelIntent,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var endTime = Java.Lang.JavaSystem.CurrentTimeMillis() + (long)remaining.TotalMilliseconds;
        var builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? new Notification.Builder(context, NotificationChannelId)
            : new Notification.Builder(context);

        builder
            .SetSmallIcon(Android.Resource.Drawable.IcDialogInfo)
            .SetContentTitle($"{activeTitle} · {modeName} active")
            .SetContentText("Time remaining")
            .SetContentIntent(openPendingIntent)
            .SetOngoing(true)
            .SetOnlyAlertOnce(true)
            .SetWhen(endTime)
            .SetUsesChronometer(true)
            .AddAction(Android.Resource.Drawable.IcMenuCloseClearCancel, $"Stop {modeName}", cancelPendingIntent);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.N)
            builder.SetChronometerCountDown(true);

        return builder.Build();
    }
}

[Service(Enabled = true, Exported = false,
    ForegroundServiceType = Android.Content.PM.ForegroundService.TypeSpecialUse)]
[MetaData(Android.Content.PM.PackageManager.PropertySpecialUseFgsSubtype,
    Value = "Keeps a user-started quiet-mode countdown reliable and restores sound at expiry")]
public sealed class DndCountdownService : Service
{
    readonly Handler _handler = new(Looper.MainLooper!);
    Action? _expiryAction;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var remaining = DndScheduler.GetRemainingMilliseconds(this);
        var displayTime = TimeSpan.FromMilliseconds(Math.Max(remaining, 1000));
        StartForeground(DndScheduler.NotificationId, DndScheduler.BuildNotification(this, displayTime));

        if (_expiryAction is not null) _handler.RemoveCallbacks(_expiryAction);
        _expiryAction = () =>
        {
            DndScheduler.Cancel(this, restoreDnd: true);
            StopSelf();
        };

        if (remaining <= 0) _handler.Post(_expiryAction);
        else _handler.PostDelayed(_expiryAction, remaining);
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        if (_expiryAction is not null) _handler.RemoveCallbacks(_expiryAction);
        base.OnDestroy();
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class DndExpiryReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null) DndScheduler.Cancel(context, restoreDnd: true);
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class DndCancelReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null) DndScheduler.Cancel(context, restoreDnd: true);
    }
}

[BroadcastReceiver(Enabled = true, Exported = true, DirectBootAware = true)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced, Intent.ActionTimeChanged, Intent.ActionTimezoneChanged])]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null)
        {
            // .NET caches the local time zone; refresh it so DateTime.Now matches the phone clock.
            TimeZoneInfo.ClearCachedData();
            DndScheduler.ResumeAfterBoot(context);
            ScheduleManager.RescheduleAll(context);
        }
    }
}
