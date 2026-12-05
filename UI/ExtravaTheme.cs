using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace Extrava;

public class ExtravaTheme : Styles
{
    /// <summary>The REM scale used without a live theme instance (16px, like the browser default).</summary>
    public const double DefaultREM = 16;

    public static ExtravaTheme? Current =>
        Application.Current?.Styles.OfType<ExtravaTheme>().FirstOrDefault();

    public static readonly StyledProperty<double> REMProperty =
        AvaloniaProperty.Register<ExtravaTheme, double>(nameof(REM), defaultValue: DefaultREM);

    public double REM
    {
        get => GetValue(REMProperty);
        set => SetValue(REMProperty, value);
    }

    public static void SetREM(double rem) => Current?.SetValue(REMProperty, rem);

    public static double GetREM() => Current?.REM ?? DefaultREM;

    public ExtravaTheme()
    {
        var resources = new ResourceDictionary();
        Resources = resources;

        // Resources: fonts, the device-state conditions ({e:dyn IsMobile, ...}), the TextBox
        // control theme, and the Match/Case/Else control themes.
        resources.MergedDictionaries.Add(Include("avares://Extrava/UI/Resources/Fonts.axaml"));
        resources.MergedDictionaries.Add(Include("avares://Extrava/UI/Resources/Conditions.axaml"));
        resources.MergedDictionaries.Add(Include("avares://Extrava/UI/Controls/TextBox/TextBox.axaml"));
        resources.MergedDictionaries.Add(Include("avares://Extrava/UI/Resources/ThemeDark.axaml"));
        resources.MergedDictionaries.Add(Include("avares://Extrava/XAML/Controls/Match.axaml"));

        // Styles: the root TopLevel font defaults and the Button styles.
        Add(new StyleInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Universal/TopLevel.axaml") });
        Add(new StyleInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Controls/Button/ButtonStyles.axaml") });
    }

    /// <summary>XAML-friendly overload (some XAML compilers dislike optional-parameter constructors).</summary>
    public ExtravaTheme(IServiceProvider? provider)
        : this() { }

    private static ResourceInclude Include(string source) =>
        new(baseUri: null) { Source = new Uri(source) };
}
