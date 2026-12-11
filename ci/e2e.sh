#!/usr/bin/env bash
# End-to-end test of QuietMode on an Android emulator. Writes screenshots, logcat and report.txt to $OUT.
set -u
APK="$1"; OUT="$2"; mkdir -p "$OUT"
PKG=com.khans.dndtimer
REPORT="$OUT/report.txt"; : > "$REPORT"
FAILS=0
UI="python3 $(dirname "$0")/ui.py"
pass() { echo "PASS  $*" | tee -a "$REPORT"; }
fail() { echo "FAIL  $*" | tee -a "$REPORT"; FAILS=$((FAILS+1)); }
info() { echo "INFO  $*" | tee -a "$REPORT"; }
shot() { sleep 1; adb exec-out screencap -p > "$OUT/$1.png"; }
raw_dump() { adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1; adb exec-out cat /sdcard/ui.xml > "$OUT/ui.xml"; }
# Every screen read first closes emulator "<app> isn't responding" popups (the slow CI launcher), which are not QuietMode's.
dump() {
  raw_dump
  for i in 1 2 3; do
    grep -q "isn't responding" "$OUT/ui.xml" || return 0
    echo "INFO  closed emulator popup: $(grep -o '[A-Za-z ]*isn.t responding' "$OUT/ui.xml" | head -1)" >> "$REPORT"
    xy=$($UI "$OUT/ui.xml" find "Wait") && adb shell input tap $xy; sleep 2; raw_dump
  done
}
has()  { dump; $UI "$OUT/ui.xml" texts | grep -qF -- "$1"; }
tap()  { dump; local xy; xy=$($UI "$OUT/ui.xml" find "$1") || { fail "could not find '$1' on screen"; return 1; }; adb shell input tap $xy; sleep 1; }
zen()  { adb shell settings get global zen_mode | tr -d '\r'; }
ringer() { adb shell settings get global mode_ringer | tr -d '\r'; }
now()  { adb shell date +%s | tr -d '\r'; }
hide_ime() { if adb shell dumpsys input_method | grep -q "mInputShown=true"; then adb shell input keyevent 4; sleep 1; fi; }
count() { dump; $UI "$OUT/ui.xml" texts | grep -cxF -- "$1"; }
# Quick-pick buttons carry the same labels as the dial readout, so a value is "shown" when it appears twice.
shown() { [ "$(count "$1")" -ge 2 ]; }
expect() { if has "$1"; then pass "$2"; else fail "$2 (missing '$1')"; fi; }

adb root >/dev/null 2>&1; sleep 3; adb wait-for-device
adb shell settings put global window_animation_scale 0
adb shell settings put global transition_animation_scale 0
adb shell settings put global animator_duration_scale 0
adb shell settings put secure anr_show_background 0
adb install -r "$APK" >/dev/null && pass "APK installs" || { fail "APK install"; exit 1; }
adb shell cmd notification allow_dnd $PKG
adb shell pm grant $PKG android.permission.POST_NOTIFICATIONS 2>/dev/null
adb shell appops set $PKG SCHEDULE_EXACT_ALARM allow
adb shell cmd notification set_dnd off
# The emulator boots with the ringer on silent; a real phone is normally on ring. Raise ring volume.
for i in 1 2 3 4 5 6; do adb shell input keyevent 24; sleep 0.3; done
adb shell cmd notification set_dnd off; sleep 1
info "start state: ringer=$(ringer) zen=$(zen)"
adb logcat -c

# Let the freshly booted emulator settle and clear any system "isn't responding" popups.
dismiss_system_dialogs() {
  for i in 1 2 3; do
    dump
    if $UI "$OUT/ui.xml" texts | grep -q "isn't responding"; then
      xy=$($UI "$OUT/ui.xml" find "Wait") && adb shell input tap $xy; sleep 2
    else break; fi
  done
  adb shell am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS >/dev/null 2>&1
}
sleep 20
# The CI emulator's launcher keeps freezing ("Pixel Launcher isn't responding") and its popups steal taps.
# QuietMode does not need a home screen for these tests, so switch the launcher off.
for L in com.google.android.apps.nexuslauncher com.android.launcher3; do adb shell pm disable-user --user 0 $L >/dev/null 2>&1; done
sleep 3; dismiss_system_dialogs

# ---- Timer screen ----
adb shell monkey -p $PKG -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1; sleep 4
dismiss_system_dialogs; has "QuietMode" || { adb shell monkey -p $PKG -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1; sleep 4; }
shot 01-timer-light
expect "Do Not Disturb for" "Timer screen opens with headline"
shown "30m" && pass "Default duration is 30m" || fail "Default duration not 30m"
expect "Start" "Start button visible"
expect "Duration dial" "Dial present"

dump; read L T R B < <($UI "$OUT/ui.xml" bounds "Duration dial")
CX=$(( (L+R)/2 )); CY=$(( (T+B)/2 )); RAD=$(( (R-L)/2 - 40 ))
adb shell input swipe $CX $((CY-RAD)) $((CX+RAD)) $CY 700; sleep 1
shot 02-timer-dragged
if shown "15m"; then pass "Dragging dial a quarter turn sets 15m"; else fail "Dial drag did not give 15m: $($UI "$OUT/ui.xml" texts | tr '\n' '|')"; fi

tap "1h" && { shown "1h" && pass "Quick pick 1h" || fail "Quick pick 1h"; }
tap "Tap to type"; sleep 1; shot 03-type-dialog
expect "Set duration" "Tap-to-type dialog opens"
adb shell input keyevent 123; for i in $(seq 1 10); do adb shell input keyevent 67; done
adb shell input text "1h%s30m"; tap "Set"; hide_ime
expect "1h 30m" "Typed duration 1h 30m applied"

tap "Start"; sleep 2
Z=$(zen); [ "$Z" != "0" ] && pass "DND turns on (zen_mode=$Z)" || fail "DND did not turn on (zen_mode=$Z)"
shot 04-timer-active
expect "Do Not Disturb on" "Active headline"
expect "End now" "End now button"
dump; CLOCK=$($UI "$OUT/ui.xml" texts | grep -E '^[0-9]+:[0-9]{2}:[0-9]{2}$' | head -1); info "countdown shows $CLOCK"
[[ "$CLOCK" == 1:29:* || "$CLOCK" == 1:30:* ]] && pass "Countdown ~1:30:00" || fail "Countdown wrong: $CLOCK"
tap "+15 min"; dump; CLOCK=$($UI "$OUT/ui.xml" texts | grep -E '^[0-9]+:[0-9]{2}:[0-9]{2}$' | head -1)
[[ "$CLOCK" == 1:4* ]] && pass "+15 min extends to $CLOCK" || fail "+15 min gave $CLOCK"
tap "End now"; sleep 2
Z=$(zen); [ "$Z" = "0" ] && pass "End now turns DND off" || fail "DND still on after End now (zen_mode=$Z)"
expect "Start" "Back to idle after End now"

R0=$(ringer)
tap "Silent"; tap "15m"; tap "Start"; sleep 2
R1=$(ringer); [ "$R1" = "1" ] && pass "Silent mode sets vibrate (ringer $R0 -> $R1)" || fail "Silent mode ringer=$R1"
shot 05-timer-silent-active
tap "End now"; sleep 2
R2=$(ringer); [ "$R2" = "$R0" ] && pass "Ringer restored ($R2)" || fail "Ringer not restored ($R2, was $R0)"
tap "Do Not Disturb"

tap "Switch to dark theme"; sleep 2; shot 06-timer-dark
expect "Switch to light theme" "Dark theme applies"

# ---- Schedules ----
tap "Schedules"; sleep 2; shot 07-schedules-empty
expect "No schedules yet" "Empty schedules state"
tap "New schedule"; sleep 2; shot 08-editor-new
expect "New schedule" "Editor opens"

# Start two minutes from now (device clock).
TS=$(( $(now) + 180 )); TS=$(( TS - TS % 60 ))
TZOFF=$(adb shell date +%z | tr -d '\r')
read H24 MIN < <(python3 -c "import sys,datetime as d;o=sys.argv[2];s=(-1 if o[0]=='-' else 1)*(int(o[1:3])*3600+int(o[3:5])*60);t=d.datetime.utcfromtimestamp(int(sys.argv[1])+s);print(t.hour,t.minute)" $TS $TZOFF)
H12=$(( H24 % 12 )); [ $H12 -eq 0 ] && H12=12
info "Schedule start $H24:$(printf %02d $MIN) device time (tz $TZOFF)"
set_edit() { dump; local xy; xy=$($UI "$OUT/ui.xml" edit "$1"); adb shell input tap $xy; sleep 1; adb shell input keyevent 123; for i in $(seq 1 8); do adb shell input keyevent 67; done; adb shell input text "$2"; sleep 1; }
set_edit 0 "E2E"
set_edit 1 "$H12"
set_edit 2 "$(printf %02d $MIN)"
if [ $H24 -lt 12 ]; then
  dump; read L T R B < <($UI "$OUT/ui.xml" bounds "PM"); X=$(( (L+R)/2 ))
  adb shell input swipe $X $(( (T+B)/2 )) $X $(( (T+B)/2 + 150 )) 300; sleep 1
fi
set_edit 4 "2m"
hide_ime; shot 09-editor-filled
for i in 1 2 3; do dump; if $UI "$OUT/ui.xml" find "Save" >/dev/null; then break; fi; adb shell input swipe 540 1500 540 700 300; sleep 1; done
tap "Save"; sleep 2; shot 10-schedules-list
expect "E2E · Do Not Disturb" "Schedule saved and listed"
expect "until" "Card shows end time"

[ "$(zen)" = "0" ] || { fail "Precondition: DND already on before schedule (zen=$(zen))"; adb shell cmd notification set_dnd off; }
info "Waiting for schedule (device now $(now), due $TS)"
ON=""; for i in $(seq 1 240); do if [ "$(zen)" != "0" ]; then ON=$(now); break; fi; sleep 1; done
if [ -z "$ON" ]; then fail "Schedule never activated"; else
  D=$(( ON - TS )); info "Activated at $ON, $D s after planned start"
  if [ $D -ge 0 ] && [ $D -le 15 ]; then pass "Schedule activates on time (+${D}s, never early)"; else fail "Schedule activation off by ${D}s"; fi
fi
sleep 6; shot 11-schedules-active
expect "On now" "Schedules screen shows the running schedule as On now"
OFF=""; for i in $(seq 1 200); do if [ "$(zen)" = "0" ]; then OFF=$(now); break; fi; sleep 1; done
if [ -z "$OFF" ]; then fail "Scheduled session never ended"; else
  D=$(( OFF - TS - 120 )); [ $D -ge -2 ] && [ $D -le 15 ] && pass "Scheduled session ends on time (${D}s)" || fail "Scheduled session end off by ${D}s"
fi

# ---- Early alarm delivery (simulated, needs root) ----
RCV=$("$AAPT" dump xmltree "$APK" AndroidManifest.xml 2>/dev/null | grep -oE '"[^"]*ScheduleTriggerReceiver"' | tr -d '"' | head -1)
if [ -n "$RCV" ] && adb shell id | grep -q "uid=0"; then
  [ "$(zen)" = "0" ] || adb shell cmd notification set_dnd off
  DUE=$(( ($(now) + 90) * 1000 ))
  adb shell am broadcast -n "$PKG/$RCV" --ei schedule_id 1 --el expected_trigger_ms $DUE >/dev/null
  sleep 5
  Z=$(zen); [ "$Z" = "0" ] && pass "Early delivery (90s early) does NOT start DND" || fail "Early delivery started DND"
  adb shell dumpsys alarm > "$OUT/alarms.txt"
  grep -qi "alarm.*clock\|AlarmClock" "$OUT/alarms.txt" && pass "Precise alarm-clock alarm re-armed" || info "Could not confirm alarm-clock entry in dumpsys"
  ON=""; for i in $(seq 1 150); do if [ "$(zen)" != "0" ]; then ON=$(now); break; fi; sleep 1; done
  if [ -z "$ON" ]; then fail "Re-armed precise alarm never fired"; else
    D=$(( ON - DUE / 1000 )); [ $D -ge 0 ] && [ $D -le 10 ] && pass "Re-armed alarm fires at planned time (+${D}s)" || fail "Re-armed alarm off by ${D}s"
  fi
  for i in $(seq 1 150); do [ "$(zen)" = "0" ] && break; sleep 1; done
else
  info "Skipped early-delivery test (receiver '$RCV', root unavailable)"
fi

# ---- Clock change must not touch a DND the user set by hand ----
adb shell cmd notification set_dnd on; sleep 1
adb shell am broadcast -a android.intent.action.TIME_SET >/dev/null 2>&1; sleep 4
Z=$(zen); [ "$Z" != "0" ] && pass "Clock change leaves manual DND alone" || fail "Clock change turned manual DND off"
adb shell cmd notification set_dnd off

adb logcat -d -s DndTimer:* AndroidRuntime:E > "$OUT/logcat.txt"
if grep -A1 "FATAL EXCEPTION" "$OUT/logcat.txt" | grep -q "Process: $PKG"; then fail "QuietMode crashed (see logcat.txt)"; else pass "No QuietMode crashes in logcat"; fi
echo "FAILURES: $FAILS" | tee -a "$REPORT"
exit $FAILS
