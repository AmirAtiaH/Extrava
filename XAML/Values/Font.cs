#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Reactive;
using Avalonia.Styling;

namespace Extrava.XAML;

// The two font-scale units. Both shape their value into double / Thickness /
// CornerRadius via Scaling, and both keep tracking their scale live:
//   rem — the theme's REM (ExtravaTheme.REM), like CSS rem
//   nem — the effective font size (the parent's on FontSize itself, the
//         element's own everywhere else), like CSS em

internal static class NemDefaults
{
    public static readonly double FontSize =
        (double)TextElement.FontSizeProperty.GetDefaultValue(typeof(Control))!;
}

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
        var fallback = Scaling.Apply(Value, ExtravaTheme.DefaultREM, targetType);

        // Without a live theme (design time, early startup) scale by the default REM instead
        // of silently binding to an inherited DataContext.
        var theme = ExtravaTheme.Current;
        if (theme is null)
            return fallback;

        return new ReflectionBindingExtension(nameof(ExtravaTheme.REM))
        {
            Source = theme,
            Mode = BindingMode.OneWay,
            Converter = new FuncValueConverter<double, object>(scale => Scaling.Apply(Value, scale, targetType)),
            FallbackValue = fallback,
        }.ProvideValue(serviceProvider);
    }
}

/// <summary>
/// em (like CSS em).
/// On FontSize: the parent's effective FontSize * Value.
/// On any other property: the element's own effective FontSize * Value.
/// Supports double, Thickness and CornerRadius targets, and style setters.
/// </summary>
public class nem : MarkupExtension
{
    public object Value { get; set; } = 1d;

    public nem() { }
    public nem(double x) => Value = x;
    public nem(double x, double y) => Value = new Vector4(x, y);
    public nem(double x, double y, double z, double w) => Value = new Vector4(x, y, z, w);

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var target = (IProvideValueTarget)serviceProvider.GetService(typeof(IProvideValueTarget))!;

        var isSetter   = target.TargetObject is Setter;
        var property   = isSetter ? ((Setter)target.TargetObject).Property : target.TargetProperty;
        var targetType = Scaling.TargetTypeOf(property);
        var isFontSize = Scaling.NameOf(property) == nameof(TextElement.FontSize);

        object ScaleBy(double fontSize) => Scaling.Apply(Value, fontSize, targetType);

        // 1) Style setters: the element does not exist yet — defer with a relative binding.
        //    FontSize itself must not bind to itself, so look at the nearest ancestor instead.
        if (isSetter)
            return new Binding
            {
                Path = nameof(TemplatedControl.FontSize),
                RelativeSource = new RelativeSource(
                    isFontSize ? RelativeSourceMode.FindAncestor : RelativeSourceMode.Self)
                {
                    AncestorType = isFontSize ? typeof(TemplatedControl) : null,
                },
                Converter = new FuncValueConverter<double, object>(ScaleBy),
                FallbackValue = ScaleBy(NemDefaults.FontSize),
            };

        // 2) Non-visual context (design time, resources, ...): apply the default font size.
        if (target.TargetObject is not StyledElement element)
            return ScaleBy(NemDefaults.FontSize);

        // 3) Live element: re-scale whenever the effective font size changes.
        IObservable<object> source = isFontSize
            ? new ParentFontSize(element, ScaleBy) // FontSize itself: scale against the parent (CSS em)
            : element.GetObservable(TextElement.FontSizeProperty, ScaleBy);

        return source.ToBinding();
    }

    /// <summary>Emits the effective FontSize of the element's current parent (default until attached).</summary>
    private sealed class ParentFontSize(StyledElement target, Func<double, object> convert) : IObservable<object>
    {
        public IDisposable Subscribe(IObserver<object> observer)
        {
            IDisposable? sizeSubscription = null;

            var parentSubscription = target.GetObservable(StyledElement.ParentProperty).Subscribe(
                new AnonymousObserver<StyledElement?>(parent =>
                {
                    sizeSubscription?.Dispose();
                    sizeSubscription = null;

                    if (parent is null)
                        observer.OnNext(convert(NemDefaults.FontSize));
                    else
                        sizeSubscription = parent
                            .GetObservable(TextElement.FontSizeProperty, convert)
                            .Subscribe(observer);
                }));

            return new Cleanup(() =>
            {
                parentSubscription.Dispose();
                sizeSubscription?.Dispose();
            });
        }
    }

    private sealed class Cleanup(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
