#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;

namespace Extrava.XAML;

/// <summary>
/// Numeric value operators (like CSS min()/max()/clamp()). Operands are numbers or
/// unit markups ({e:rw 50}, {e:rem 1.2}, another value op …). When every operand is a
/// constant the result is computed once; otherwise a MultiBinding re-evaluates whenever
/// any operand binding pushes. Scalar numeric targets only (Width, FontSize, Opacity …).
/// </summary>
public abstract class ValueOp : MarkupExtension
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }
    public object? Third { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var operands = Third is null ? new[] { Lhs, Rhs } : new[] { Lhs, Rhs, Third };
        if (Array.Exists(operands, operand => operand is null))
            throw new InvalidOperationException(
                $"'{GetType().Name}' needs two or three operands, e.g. {{e:{GetType().Name} 100, {{e:rw 60}}, 400}}.");

        // All-constant operands fold into one number right away.
        if (Array.TrueForAll(operands, operand => operand is not null && operand is not BindingBase))
        {
            var numbers = new double[operands.Length];
            for (var i = 0; i < operands.Length; i++)
                numbers[i] = Number(operands[i]);
            return Apply(numbers);
        }

        var binding = new MultiBinding { Converter = new OpConverter(this), Mode = BindingMode.OneWay };
        foreach (var operand in operands)
        {
            // A nested unit markup resolves against whatever control receives the
            // MultiBinding (FindAncestor and Self bindings work there); a constant
            // rides along as a pathless binding over its own number.
            binding.Bindings.Add(operand is BindingBase unit
                ? unit
                : new Binding { Source = Number(operand) });
        }

        return binding;
    }

    protected abstract double Apply(double[] values);

    /// <summary>Parses an operand as a number — XAML attribute values arrive as text.</summary>
    private static double Number(object? value) => value switch
    {
        double number => number,
        string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            => parsed,
        IConvertible convertible => Convert.ToDouble(convertible, CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException(
            $"'{value}' ({value?.GetType().Name}) is not a number; value operators are scalar-numeric."),
    };

    private static bool TryNumber(object? value, out double number)
    {
        switch (value)
        {
            case double d:
                number = d;
                return true;
            case string text:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            case IConvertible convertible:
                number = Convert.ToDouble(convertible, CultureInfo.InvariantCulture);
                return true;
            default:
                number = 0;
                return false;
        }
    }

    private sealed class OpConverter(ValueOp owner) : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var numbers = new double[values.Count];
            for (var i = 0; i < values.Count; i++)
            {
                // An operand that fails to resolve (or resolves non-numeric) produces
                // no value at all rather than a wrong one.
                if (!TryNumber(values[i], out numbers[i]))
                    return AvaloniaProperty.UnsetValue;
            }

            return owner.Apply(numbers);
        }
    }
}

// {e:min a, b}  — the smallest operand, like CSS min(). A third operand fits the
//                 constructor; for more, nest: {e:min {e:min a, b}, c}.
public sealed class min : ValueOp
{
    public min() { }
    public min(object? a, object? b) { Lhs = a; Rhs = b; }
    public min(object? a, object? b, object? c) { Lhs = a; Rhs = b; Third = c; }

    protected override double Apply(double[] values)
    {
        var result = values[0];
        for (var i = 1; i < values.Length; i++)
            result = Math.Min(result, values[i]);
        return result;
    }
}

// {e:max a, b}  — the largest operand, like CSS max().
public sealed class max : ValueOp
{
    public max() { }
    public max(object? a, object? b) { Lhs = a; Rhs = b; }
    public max(object? a, object? b, object? c) { Lhs = a; Rhs = b; Third = c; }

    protected override double Apply(double[] values)
    {
        var result = values[0];
        for (var i = 1; i < values.Length; i++)
            result = Math.Max(result, values[i]);
        return result;
    }
}

// {e:clamp min, val, max} — val limited to [min, max], like CSS clamp(). If max < min,
//                          min wins (the CSS definition: max(min, min(val, max))).
// The fluid-typography pattern: FontSize="{e:clamp 12, {e:rw 3}, 40}".
public sealed class clamp : ValueOp
{
    public clamp() { }
    public clamp(object? min, object? val, object? max) { Lhs = min; Rhs = val; Third = max; }

    protected override double Apply(double[] values) =>
        Math.Max(values[0], Math.Min(values[1], values[2]));
}
