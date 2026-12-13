using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace Extrava;

public class ExtravaTheme : Styles
{
    public const double DefaultREM = 16;

    public static ExtravaTheme? Current =>
        Application.Current?.Styles.OfType<ExtravaTheme>().FirstOrDefault();

    public static readonly StyledProperty<double> _REM =
        AvaloniaProperty.Register<ExtravaTheme, double>(nameof(REM), defaultValue: 16);
    public double REM
    {
       get => this.GetValue(_REM);
       set => SetValue(_REM, value);
    }

    public static void SetREM(double rem)
    {
        Application.Current?.Styles.OfType<ExtravaTheme>().FirstOrDefault()?.REM = rem;
    }
    public static double GetREM()
    {
        return Application.Current?.Styles.OfType<ExtravaTheme>().FirstOrDefault()?.REM ?? 16;
    }

    public ExtravaTheme(IServiceProvider? provider = null)
    {
        // Initialize Resources and load merged resource dictionaries (e.g. Fonts.axaml)
        //var resourceDictionary = new ResourceDictionary();
        //resourceDictionary.MergedDictionaries.Add(new ResourceInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Resources/Fonts.axaml") });
        //resourceDictionary.MergedDictionaries.Add(new ResourceInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Resources/Conditions.axaml") });
        //Resources = resourceDictionary;

        // 2. Add StyleIncludes directly into this theme instance (Styles collection)
        //Add(new StyleInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Universal/TopLevel.axaml") });
        //Add(new StyleInclude(baseUri: null) { Source = new Uri("avares://Extrava/UI/Controles/Button/ButtonStyles.axaml") });
        //Resources.MergedDictionaries.Add(new ResourceInclude(baseUri: null) { Source = new Uri("avares://Extrava/XAML/Conds/Match.axaml") });
    }
}
