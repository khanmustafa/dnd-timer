using Android.App;
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Core.Content;
using AndroidX.Core.View;
using Google.Android.Material.BottomNavigation;
using Google.Android.Material.Button;
using Google.Android.Material.Navigation;
using Orientation = Android.Widget.Orientation;

namespace DndTimer;

/// <summary>
/// Material 3 colour roles. On Android 12+ they come from the wallpaper (Material You),
/// otherwise from a fixed purple baseline palette.
/// </summary>
public sealed class Palette
{
    public bool Dark;
    public Color Primary, OnPrimary, PrimaryContainer, OnPrimaryContainer;
    public Color SecondaryContainer, OnSecondaryContainer;
    public Color Surface, SurfaceContainer, SurfaceContainerHigh, OnSurface, OnSurfaceVariant, OutlineVariant;
    public Color Success, SuccessContainer, OnSuccessContainer, Error, ErrorContainer, OnErrorContainer;

    public static Palette For(Context context, bool dark)
    {
        var p = new Palette { Dark = dark };
        if (Build.VERSION.SdkInt >= BuildVersionCodes.S)
        {
            Color C(int id) => new(ContextCompat.GetColor(context, id));
            if (dark)
            {
                p.Primary = C(Android.Resource.Color.SystemAccent1200); p.OnPrimary = C(Android.Resource.Color.SystemAccent1800);
                p.PrimaryContainer = C(Android.Resource.Color.SystemAccent1700); p.OnPrimaryContainer = C(Android.Resource.Color.SystemAccent1100);
                p.SecondaryContainer = C(Android.Resource.Color.SystemAccent2700); p.OnSecondaryContainer = C(Android.Resource.Color.SystemAccent2100);
                var n900 = C(Android.Resource.Color.SystemNeutral1900); var n800 = C(Android.Resource.Color.SystemNeutral2800);
                p.Surface = n900; p.SurfaceContainer = Blend(n900, n800, .35f); p.SurfaceContainerHigh = Blend(n900, n800, .65f);
                p.OnSurface = C(Android.Resource.Color.SystemNeutral1100); p.OnSurfaceVariant = C(Android.Resource.Color.SystemNeutral2200);
                p.OutlineVariant = C(Android.Resource.Color.SystemNeutral2700);
            }
            else
            {
                p.Primary = C(Android.Resource.Color.SystemAccent1600); p.OnPrimary = Color.White;
                p.PrimaryContainer = C(Android.Resource.Color.SystemAccent1100); p.OnPrimaryContainer = C(Android.Resource.Color.SystemAccent1900);
                p.SecondaryContainer = C(Android.Resource.Color.SystemAccent2100); p.OnSecondaryContainer = C(Android.Resource.Color.SystemAccent2900);
                p.Surface = C(Android.Resource.Color.SystemNeutral110); p.SurfaceContainer = C(Android.Resource.Color.SystemNeutral250);
                p.SurfaceContainerHigh = C(Android.Resource.Color.SystemNeutral2100);
                p.OnSurface = C(Android.Resource.Color.SystemNeutral1900); p.OnSurfaceVariant = C(Android.Resource.Color.SystemNeutral2700);
                p.OutlineVariant = C(Android.Resource.Color.SystemNeutral2200);
            }
        }
        else if (dark)
        {
            p.Primary = Color.Rgb(208, 188, 255); p.OnPrimary = Color.Rgb(56, 30, 114);
            p.PrimaryContainer = Color.Rgb(79, 55, 139); p.OnPrimaryContainer = Color.Rgb(234, 221, 255);
            p.SecondaryContainer = Color.Rgb(74, 68, 88); p.OnSecondaryContainer = Color.Rgb(232, 222, 248);
            p.Surface = Color.Rgb(20, 18, 24); p.SurfaceContainer = Color.Rgb(33, 31, 38); p.SurfaceContainerHigh = Color.Rgb(43, 41, 48);
            p.OnSurface = Color.Rgb(230, 224, 233); p.OnSurfaceVariant = Color.Rgb(202, 196, 208); p.OutlineVariant = Color.Rgb(73, 69, 79);
        }
        else
        {
            p.Primary = Color.Rgb(103, 80, 164); p.OnPrimary = Color.White;
            p.PrimaryContainer = Color.Rgb(234, 221, 255); p.OnPrimaryContainer = Color.Rgb(33, 0, 93);
            p.SecondaryContainer = Color.Rgb(232, 222, 248); p.OnSecondaryContainer = Color.Rgb(29, 25, 43);
            p.Surface = Color.Rgb(254, 247, 255); p.SurfaceContainer = Color.Rgb(243, 237, 247); p.SurfaceContainerHigh = Color.Rgb(236, 230, 240);
            p.OnSurface = Color.Rgb(29, 27, 32); p.OnSurfaceVariant = Color.Rgb(73, 69, 79); p.OutlineVariant = Color.Rgb(202, 196, 208);
        }
        p.Success = dark ? Color.Rgb(143, 220, 185) : Color.Rgb(30, 110, 74);
        p.SuccessContainer = dark ? Color.Rgb(24, 70, 50) : Color.Rgb(205, 240, 222);
        p.OnSuccessContainer = dark ? Color.Rgb(190, 240, 214) : Color.Rgb(0, 50, 30);
        p.Error = dark ? Color.Rgb(255, 180, 171) : Color.Rgb(179, 38, 30);
        p.ErrorContainer = dark ? Color.Rgb(140, 29, 24) : Color.Rgb(249, 222, 220);
        p.OnErrorContainer = dark ? Color.Rgb(249, 222, 220) : Color.Rgb(65, 14, 11);
        return p;
    }

    static Color Blend(Color a, Color b, float t) => Color.Rgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

/// <summary>Small factory for the app's Material 3 building blocks, built in code.</summary>
public sealed class UiKit(Activity activity, Palette palette)
{
    public readonly Palette P = palette;
    readonly float _density = activity.Resources?.DisplayMetrics?.Density ?? 1f;
    public static readonly Typeface Medium = Typeface.Create("sans-serif-medium", TypefaceStyle.Normal)!;
    public static readonly Typeface Regular = Typeface.Create("sans-serif", TypefaceStyle.Normal)!;

    public int Dp(float value) => (int)(value * _density + .5f);

    public void EdgeToEdge(Window window)
    {
        WindowCompat.SetDecorFitsSystemWindows(window, false);
        window.SetStatusBarColor(Color.Transparent);
        window.SetNavigationBarColor(Color.Transparent);
        var controller = WindowCompat.GetInsetsController(window, window.DecorView);
        controller.AppearanceLightStatusBars = !P.Dark;
        controller.AppearanceLightNavigationBars = !P.Dark;
    }

    /// <summary>Keeps content below the status bar once the app draws edge to edge.</summary>
    public static void PadTopForStatusBar(View view, int extraPx) =>
        view.SetOnApplyWindowInsetsListener(new TopInsetListener(extraPx));

    public LinearLayout Row()
    {
        var v = new LinearLayout(activity) { Orientation = Orientation.Horizontal };
        v.SetGravity(GravityFlags.CenterVertical); return v;
    }

    public LinearLayout Column() => new(activity) { Orientation = Orientation.Vertical };

    public TextView Text(string value, float sp, Color color, Typeface? typeface = null)
    {
        var v = new TextView(activity) { Text = value, TextSize = sp };
        v.SetTextColor(color); v.SetTypeface(typeface ?? Regular, TypefaceStyle.Normal); return v;
    }

    public GradientDrawable Rounded(Color fill, float radiusDp, Color? stroke = null)
    {
        var d = new GradientDrawable(); d.SetColor(fill); d.SetCornerRadius(Dp(radiusDp));
        if (stroke is not null) d.SetStroke(Dp(1), stroke.Value);
        return d;
    }

    public Drawable Icon(int resource, Color tint)
    {
        var d = ContextCompat.GetDrawable(activity, resource)!.Mutate()!;
        d.SetTint(tint.ToArgb()); return d;
    }

    public void StartIcon(TextView view, int resource, Color tint, float sizeDp = 18)
    {
        var d = Icon(resource, tint); d.SetBounds(0, 0, Dp(sizeDp), Dp(sizeDp));
        view.SetCompoundDrawablesRelative(d, null, null, null); view.CompoundDrawablePadding = Dp(8);
    }

    public MaterialButton IconButton(int resource, Color tint, string description)
    {
        var b = new MaterialButton(activity)
        {
            Text = "", ContentDescription = description, CornerRadius = Dp(24), InsetTop = 0, InsetBottom = 0,
            Icon = Icon(resource, tint), IconTint = ColorStateList.ValueOf(tint), IconSize = Dp(24),
            IconPadding = 0, IconGravity = MaterialButton.IconGravityTextStart
        };
        b.SetMinWidth(0); b.SetMinimumWidth(0); b.SetMinHeight(0); b.SetMinimumHeight(0); b.SetPadding(0, 0, 0, 0);
        b.BackgroundTintList = ColorStateList.ValueOf(Color.Transparent);
        return b;
    }

    public MaterialButton Button(string text, Color background, Color foreground, int? iconResource = null)
    {
        var b = new MaterialButton(activity) { Text = text, TextSize = 16, CornerRadius = Dp(32), InsetTop = 0, InsetBottom = 0 };
        b.SetAllCaps(false); b.LetterSpacing = 0; b.SetTypeface(Medium, TypefaceStyle.Normal);
        b.SetTextColor(foreground); b.BackgroundTintList = ColorStateList.ValueOf(background);
        if (iconResource is int res)
        {
            b.Icon = Icon(res, foreground); b.IconTint = ColorStateList.ValueOf(foreground);
            b.IconGravity = MaterialButton.IconGravityTextStart; b.IconPadding = Dp(8);
        }
        return b;
    }

    public MaterialButton Filled(string text, int? icon = null) => Button(text, P.Primary, P.OnPrimary, icon);
    public MaterialButton Tonal(string text, int? icon = null) => Button(text, P.SecondaryContainer, P.OnSecondaryContainer, icon);

    public TextView Chip(string text)
    {
        var chip = Text(text, 14, P.OnSurfaceVariant, Medium);
        chip.Gravity = GravityFlags.Center; chip.SetPadding(Dp(16), 0, Dp(16), 0);
        chip.Clickable = true; chip.Focusable = true; SetChip(chip, false); return chip;
    }

    public void SetChip(TextView chip, bool selected)
    {
        chip.Background = selected ? Rounded(P.SecondaryContainer, 10) : Rounded(Color.Transparent, 10, P.OutlineVariant);
        chip.SetTextColor(selected ? P.OnSecondaryContainer : P.OnSurfaceVariant);
    }

    /// <summary>Material 3 segmented button. Returns the view; call the returned select action to change it.</summary>
    public LinearLayout Segmented((string Label, int Icon)[] items, int selected, Action<int> onChange, out Action<int> select)
    {
        var group = Row(); group.Background = Rounded(Color.Transparent, 24, P.OutlineVariant);
        group.SetPadding(Dp(1), Dp(1), Dp(1), Dp(1));
        var segments = new List<(LinearLayout Box, ImageView Icon, TextView Label)>();
        void Apply(int index)
        {
            for (var i = 0; i < segments.Count; i++)
            {
                var on = i == index; var (box, icon, label) = segments[i];
                var fg = on ? P.OnSecondaryContainer : P.OnSurface;
                box.Background = on ? Rounded(P.SecondaryContainer, 23) : Rounded(Color.Transparent, 23);
                label.SetTextColor(fg); icon.SetImageDrawable(Icon(on ? Resource.Drawable.ic_check : items[i].Icon, fg));
                box.ContentDescription = $"{items[i].Label}, {(on ? "selected" : "not selected")}";
            }
        }
        for (var i = 0; i < items.Length; i++)
        {
            var index = i;
            // Icon and label sit together in the middle of each segment.
            var box = Row(); box.SetGravity(GravityFlags.Center); box.Clickable = true; box.Focusable = true;
            var icon = new ImageView(activity);
            box.AddView(icon, new LinearLayout.LayoutParams(Dp(18), Dp(18)) { RightMargin = Dp(8) });
            var label = Text(items[i].Label, 14, P.OnSurface, Medium); label.SetSingleLine(true);
            box.AddView(label);
            box.Click += (_, _) => { Apply(index); onChange(index); };
            segments.Add((box, icon, label)); group.AddView(box, new LinearLayout.LayoutParams(0, -1, 1));
        }
        Apply(selected); select = Apply; return group;
    }

    public const int NavTimer = 1, NavSchedules = 2;

    public BottomNavigationView BottomNav(int selectedId, Action<int> onSelect)
    {
        var nav = new BottomNavigationView(activity) { Elevation = 0 };
        nav.Menu.Add(0, NavTimer, 0, new Java.Lang.String("Timer"))!.SetIcon(Resource.Drawable.ic_timer);
        nav.Menu.Add(0, NavSchedules, 1, new Java.Lang.String("Schedules"))!.SetIcon(Resource.Drawable.ic_schedule);
        nav.SetBackgroundColor(P.SurfaceContainer);
        nav.ItemIconTintList = Checked(P.OnSecondaryContainer, P.OnSurfaceVariant);
        nav.ItemTextColor = Checked(P.OnSurface, P.OnSurfaceVariant);
        nav.ItemActiveIndicatorColor = ColorStateList.ValueOf(P.SecondaryContainer);
        nav.LabelVisibilityMode = NavigationBarView.LabelVisibilityLabeled;
        nav.SelectedItemId = selectedId;
        nav.SetOnItemSelectedListener(new NavListener(id => { if (id != selectedId) onSelect(id); }));
        return nav;
    }

    static ColorStateList Checked(Color on, Color off) => new(
        [[Android.Resource.Attribute.StateChecked], []], [on.ToArgb(), off.ToArgb()]);

    sealed class NavListener : Java.Lang.Object, NavigationBarView.IOnItemSelectedListener
    {
        readonly Action<int> _onSelect;
        public NavListener(Action<int> onSelect) => _onSelect = onSelect;
        // Returning false keeps the current tab highlighted; each tab is its own screen.
        public bool OnNavigationItemSelected(IMenuItem item) { _onSelect(item.ItemId); return false; }
    }

    sealed class TopInsetListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        readonly int _extra;
        public TopInsetListener(int extra) => _extra = extra;
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
#pragma warning disable CA1422 // SystemWindowInsetTop is fine for a simple top inset on all supported versions.
            v.SetPadding(v.PaddingLeft, insets.SystemWindowInsetTop + _extra, v.PaddingRight, v.PaddingBottom);
#pragma warning restore CA1422
            return insets;
        }
    }
}
