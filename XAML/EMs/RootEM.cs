#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Extrava.XAML;

/// <summary>
/// rem (like CSS rem): scales by ExtravaTheme.REM.
/// Supports double, Thickness and CornerRadius targets.
/// </summary>
public class rem : MarkupExtension
{
    public object Value { get; set; } = 1d;

    public rem() { }
    public rem(double x) => Value = x;
    public rem(double x, double y) => Value = new Vector4(x, y);
    public rem(double x, double y, double z, double w) => Value = new Vector4(x, y, z, w);

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var target = serviceProvider.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget;
        var targetType = Scaling.TargetTypeOf(target?.TargetProperty);

        return new ReflectionBindingExtension(nameof(ExtravaTheme.REM))
        {
            Source = ExtravaTheme.Current,
            Mode = BindingMode.OneWay,
            Converter = new FuncValueConverter<double, object>(scale => Scaling.Apply(Value, scale, targetType)),
        }.ProvideValue(serviceProvider);
    }
}