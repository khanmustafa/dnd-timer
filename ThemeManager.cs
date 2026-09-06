using Android.Content;

namespace DndTimer;

public static class ThemeManager
{
    const string PreferencesName = "appearance";
    const string DarkThemeKey = "dark_theme";

    public static bool IsDark(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.GetBoolean(DarkThemeKey, false);

    public static void SetDark(Context context, bool dark) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!.PutBoolean(DarkThemeKey, dark)!.Apply();
}
