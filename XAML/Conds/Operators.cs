#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace Extrava.XAML;

public interface ICondition
{
    bool Evaluate(object? subject);
}

/// <summary>
/// Base of all conditions. A condition is its own markup extension: the XAML compiler
/// creates it from {e:...} (or &lt;e:...&gt;), ProvideValue resolves any binding operands,
/// and the very same object evaluates against the subject — no wrapper classes.
/// </summary>
public abstract class Condition : MarkupExtension, ICondition, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private readonly List<Operand> _operands = new();

    public abstract bool Evaluate(object? subject);

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        ResolveBindingOperands();

        // Object slots (e.g. Case.Cond, resources) receive the condition itself; real bool
        // properties receive a Binding over an operand that mirrors Evaluate() and is
        // re-pushed on every RaiseChanged. (IBinding itself is not implementable in a
        // compiled-XAML assembly, so a plain Binding is used.) The subject is null here —
        // conditions used on plain bool properties must set their operands explicitly.
        var target = serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget provider
            ? provider.TargetProperty switch
            {
                AvaloniaProperty property => property.PropertyType,
                PropertyInfo property => property.PropertyType,
                _ => null,
            }
            : null;

        return target is not null && IsBool(target) ? CreateBoolBinding() : this;
    }

    private static bool IsBool(Type type) =>
        type == typeof(bool) || type == typeof(bool?);

    private Binding CreateBoolBinding()
    {
        var operand = new Operand();

        void Update() => operand.Value = Evaluate(null);
        Update();
        PropertyChanged += (_, _) => Update();

        return new Binding { Source = operand, Path = nameof(Operand.Value) };
    }

    /// <summary>Raises PropertyChanged so the hosting Match re-evaluates.</summary>
    protected void RaiseChanged() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    /// <summary>
    /// Replaces Binding operands (e.g. Lhs="{Binding X, Source=...}") with their live values,
    /// and re-raises on every binding change. Bindings need an explicit Source: a condition is
    /// not part of the tree, so DataContext cannot flow into it.
    /// </summary>
    private void ResolveBindingOperands()
    {
        foreach (var prop in GetType().GetProperties())
        {
            if (prop.GetIndexParameters().Length > 0 || !prop.CanWrite)
                continue;

            if (prop.GetValue(this) is not BindingBase binding)
                continue;

            var operand = new Operand();
            operand.Bind(Operand.ValueProperty, binding);
            _operands.Add(operand);

            operand.PropertyChanged += (_, e) =>
            {
                if (e.Property == Operand.ValueProperty)
                {
                    prop.SetValue(this, operand.Value);
                    RaiseChanged();
                }
            };

            prop.SetValue(this, operand.Value);
        }
    }

    /// <summary>Hosts the live value of a bound operand.</summary>
    private sealed class Operand : AvaloniaObject
    {
        public static readonly StyledProperty<object?> ValueProperty =
            AvaloniaProperty.Register<Operand, object?>(nameof(Value));

        public object? Value
        {
            get => GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }
    }
}

internal static class Conditions
{
    public static bool Evaluate(object? operand, object? subject) => operand switch
    {
        ICondition condition => condition.Evaluate(subject),
        bool boolean => boolean,
        null => false,
        _ => throw new ArgumentException(
            $"'{operand.GetType()}' is not a condition. Use a bool, a binding to bool, or one of the condition markups."),
    };

    public static int Compare(object? left, object? right)
    {
        if (left is null) return right is null ? 0 : -1;
        if (right is null) return 1;

        // Allow numeric text ("75") against numeric operands and vice versa — invariant, not current culture.
        if (IsNumeric(left) && TryParseNumber(right, out var rightNumber))
            right = rightNumber;
        else if (IsNumeric(right) && TryParseNumber(left, out var leftNumber))
            left = leftNumber;

        if (IsNumeric(left) && IsNumeric(right))
            return Convert.ToDouble(left).CompareTo(Convert.ToDouble(right));

        if (left is string leftText && right is string rightText)
            return string.Compare(leftText, rightText, StringComparison.Ordinal);

        if (left is IComparable comparable &&
            (left.GetType().IsInstanceOfType(right) || right.GetType().IsInstanceOfType(left)))
            return comparable.CompareTo(right);

        throw new ArgumentException($"Cannot compare '{left.GetType()}' with '{right.GetType()}'.");
    }

    private static bool TryParseNumber(object value, out double number)
    {
        if (value is string text)
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

        number = 0;
        return false;
    }

    private static bool IsNumeric(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}

// --- comparisons: {e:eq rhs} compares the subject with rhs; {e:eq lhs, rhs} compares two operands.

public sealed class eq : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public eq() { }
    public eq(object? rhs) => Rhs = rhs;
    public eq(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) == 0;
}

public sealed class neq : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public neq() { }
    public neq(object? rhs) => Rhs = rhs;
    public neq(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) != 0;
}

public sealed class gt : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public gt() { }
    public gt(object? rhs) => Rhs = rhs;
    public gt(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) > 0;
}

public sealed class gte : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public gte() { }
    public gte(object? rhs) => Rhs = rhs;
    public gte(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) >= 0;
}

public sealed class lt : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public lt() { }
    public lt(object? rhs) => Rhs = rhs;
    public lt(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) < 0;
}

public sealed class lte : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public lte() { }
    public lte(object? rhs) => Rhs = rhs;
    public lte(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) => Conditions.Compare(Lhs ?? subject, Rhs) <= 0;
}

// --- logic

public sealed class and : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public and() { }
    public and(object? lhs) => Lhs = lhs;
    public and(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.Evaluate(Lhs ?? subject, subject) && Conditions.Evaluate(Rhs, subject);
}

public sealed class or : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public or() { }
    public or(object? lhs) => Lhs = lhs;
    public or(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.Evaluate(Lhs ?? subject, subject) || Conditions.Evaluate(Rhs, subject);
}

public sealed class not : Condition
{
    public object? Cond { get; set; }

    public not() { }
    public not(object? cond) => Cond = cond;

    public override bool Evaluate(object? subject) => !Conditions.Evaluate(Cond, subject);
}

public sealed class isnull : Condition
{
    public override bool Evaluate(object? subject) => subject is null;
}

public sealed class issome : Condition
{
    public override bool Evaluate(object? subject) => subject is not null;
}
