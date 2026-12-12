# QuietMode for Android

A compact native **.NET for Android** app for timed and scheduled quiet sessions. Choose Do Not Disturb or Silent, select a duration, and let QuietMode restore the previous sound state automatically.

The launcher icon combines a quiet crescent moon with a small clock detail to represent timed silence.

Current version: **5.3**

## Features

- Material 3 interface using the official Android Material Components library
- Precise duration entry from 1 minute to 24 hours
- Flexible duration formats such as `45m`, `1h 30m`, `2h`, or plain minutes such as `90`
- Quick presets for 15, 30, 45, 60, 90, and 120 minutes
- Do Not Disturb and Silent/Vibrate modes for timers and schedules
- Up to 10 named schedules with selectable weekdays
- Enable, disable, edit, or delete each schedule independently
- Pause all schedules until a day picked on a calendar (up to a year ahead); they switch back on by themselves, or tap Resume now
- Background-readiness checklist for DND, notification, and exact-alarm access
- Schedules remain paused until all required background permissions are ready
- Automatic schedule recovery after reboot, app update, clock change, or time-zone change
- On-time schedule starts: if the phone delivers an alarm early (common on Xiaomi, Realme, OPPO, OnePlus and Vivo), QuietMode waits and re-arms a precise alarm-clock alarm for the exact minute
- Scheduled sessions always end at start + duration, even if Android delivered the start slightly late
- Pixel-style Material You design: wallpaper-based colours on Android 12+, bottom navigation, drag-to-set timer dial, one-screen timer with +15 min and End actions
- Live countdown in the app and notification panel
- Stop action directly in the active-mode notification
- Automatic restoration when the countdown expires
- Foreground countdown service with an exact-alarm fallback
- Timer recovery after a device restart
- Android 15-compatible app-specific DND behavior
- Native C# implementation using the official Android Material Components binding
- Material 3 scrolling bottom-sheet schedule editor with wheel-based start-time selection and direct duration entry
- Timer/Schedules capsule navigation at the top of both screens
- Swipe left on the Timer to open Schedules, and swipe right on Schedules to go back (swipes on the dial while it can be dragged, and on switches, are left alone)
- Persistent light and dark appearance options
- Optional one-time Google Play support purchase; every feature remains available without payment
- Smaller ARM64 release APK optimized for modern Android phones

## Requirements

- .NET 9 SDK
- .NET Android workload
- Android SDK API 35
- Android 6.0 (API 23) or newer device

The UI uses `Xamarin.Google.Android.Material` 1.14.0.6 and Google Play Billing Client 8.3 through their .NET Android bindings.

Install the workload with:

```powershell
dotnet workload install android
```

## Build an APK

From this project directory:

```powershell
dotnet publish .\DndTimer.csproj -c Release -f net9.0-android
```

The signed APK is generated in:

```text
bin\Release\net9.0-android\android-arm64\com.khans.dndtimer-Signed.apk
```

If your Android SDK is in a custom location:

```powershell
dotnet publish .\DndTimer.csproj -c Release -f net9.0-android `
  -p:AndroidSdkDirectory="C:\path\to\android-sdk"
```

## First-time setup

Android controls these privileges through system settings. The app guides the user to the relevant screen when access is missing:

1. Allow notification permission on Android 13 and newer.
2. Grant **sound mode control** access to QuietMode.
3. Grant **Alarms & reminders** access on Android 12 and newer.

The notification remains visible while a session is active because Android uses it for the foreground countdown service.

### Background setup

The schedule screen displays a readiness checklist. All three items must be ready before a schedule can be enabled:

1. **Sound mode control** allows the app to activate and restore DND or Silent mode.
2. **Notifications allowed** lets Android display the required foreground countdown notification.
3. **Exact alarms allowed** lets schedules run at the selected time, including while the device is idle.

If setup is incomplete, a new schedule is saved in a paused state. Select **Fix setup**, grant the requested system access, return to the app, and enable the schedule. Granting exact-alarm access causes the app to reschedule all enabled entries immediately.

## Schedules

Open **Schedules** from the top capsule navigation, then select **Add schedule**. Each entry contains:

- A title
- A start time and selected weekdays
- A DND or Silent/Vibrate duration from 1 minute to 24 hours
- An enabled/disabled toggle

The app stores all schedules locally on the device. Up to 10 schedules can be active. Durations are shown in compact hour/minute form, and off times that cross midnight are marked as tomorrow. When sessions overlap in the same mode, QuietMode remains active until the latest end time and then restores the sound state that existed before the first session began.

## How restoration works

When a session starts, the app saves the current interruption filter and ringer state. DND blocks interruptions; Silent switches the phone to Vibrate without enabling DND or changing alarms. QuietMode schedules an exact alarm and starts a foreground countdown service. Either path can restore the saved sound state when time expires, remove the notification, and clear the timer state.

On Android 15 and newer, third-party apps no longer directly control the global DND state. Android represents the app's request as an app-specific automatic rule; ending the session deactivates this app's contribution without disabling unrelated DND rules.

## Project structure

- `MainActivity.cs` — Android 14-style UI and permission flow
- `DndScheduler.cs` — DND state, countdown service, alarms, notification, and receivers
- `DurationText.cs` — shared 24-hour duration parsing and formatting
- `ScheduleManager.cs` — schedule persistence, daily alarm calculation, and background trigger receiver
- `ScheduleActivity.cs` — Material 3 schedule list, readiness checklist, and bottom-sheet editor
- `SupportManager.cs` — optional one-time Google Play support purchase
- `QuietDial.cs` — drag-to-set dial and countdown ring
- `Ui.cs` — Material You palette and shared UI components
- `ThemeManager.cs` — persisted light and dark appearance preference
- `Resources/values/styles.xml` — Material 3 application theme
- `Resources/mipmap-*` — density-specific launcher icons
- `Properties/AndroidManifest.xml` — required Android permissions
- `DndTimer.csproj` — .NET Android project configuration

## Install on a connected device

With Android platform tools installed and USB debugging enabled:

```powershell
adb install -r .\bin\Release\net9.0-android\android-arm64\com.khans.dndtimer-Signed.apk
```

## Optional Google Play support

QuietMode includes an optional, non-consumable one-time support purchase. No timer, schedule, theme, or sound-mode feature is locked behind payment. The app obtains the localized price from Google Play rather than hard-coding a currency amount.

Create and activate a one-time product with ID `support_quietmode` in Play Console. Billing can be tested only when the app is installed through a Google Play testing or release track using an authorized tester account; a sideloaded APK displays a Play availability message instead.

## Important

Device manufacturers may apply additional battery restrictions. If the timer is interrupted on a heavily customized Android device, allow QuietMode to run in the background or exclude it from vendor battery optimization.

If a schedule does not activate:

1. Open **Schedules**.
2. Confirm the background checklist reports **Ready for automatic schedules**.
3. Confirm the schedule toggle is enabled and its next-run time is correct.
4. Check the manufacturer's battery settings and allow background activity for QuietMode.
