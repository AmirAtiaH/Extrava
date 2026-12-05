using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Reactive;
using Avalonia.Styling;

namespace Extrava.XAML;

public interface ICondition
{
    bool Evaluate(object? subject);
}

/// <summary>
/// Base of all conditions. A condition is its own markup extension: the XAML compiler
/// creates it from {e:...} (or &lt;e:...&gt;), and the very same object evaluates against
/// the subject — no wrapper classes.
///
/// On a real bool property (e.g. IsVisible="{e:eq ...}") the condition produces a Binding
/// that mirrors Evaluate() and is re-pushed on every change; in a style setter the value
/// is instanced once per styled control, so the produced MultiBinding anchors the
/// condition to each target when the style applies. In an object slot (Case.When,
/// a resource, or another condition's operand) the condition is returned as-is, with its
/// Binding / dynamic-resource operands still unresolved; the consumer later anchors it
/// (Condition.Anchor) to a live control, which is what lets RelativeSource operands
/// ({e:rw ...}) and resource operands ({e:dyn Key}) resolve and update.
/// </summary>
public abstract class Condition : MarkupExtension, ICondition, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();
    private readonly List<IDisposable> _live = new();
    private readonly List<(PropertyInfo property, object? original)> _originals = new();
    private AvaloniaObject? _anchor;
    private AvaloniaObject? _deadAnchor;
    private bool _anchored;

    public abstract bool Evaluate(object? subject);

    private PropertyInfo[] OperandProperties => PropertyCache.GetOrAdd(
        GetType(), static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance));

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget provider)
        {
            // Style setters: the value is instanced once per styled control, so the
            // condition cannot be anchored here — SetterBinding anchors it to each
            // target when the style applies.
            if (provider.TargetObject is Setter setter &&
                setter.Property is { } setterProperty && IsBool(setterProperty.PropertyType))
                return SetterBinding.Create(this);

            var targetType = provider.TargetProperty switch
            {
                AvaloniaProperty property => property.PropertyType,
                PropertyInfo property => property.PropertyType,
                _ => null,
            };

            // Real bool properties receive a Binding over an operand that mirrors Evaluate()
            // and is re-pushed on every RaiseChanged. (IBinding itself is not implementable
            // in a compiled-XAML assembly, so a plain Binding is used.)
            if (targetType is not null && IsBool(targetType))
                return CreateBoolBinding(provider.TargetObject as AvaloniaObject);
        }

        // Object slots (Case.When, resources, nested operands) receive this condition
        // unresolved; the consumer anchors it later (Match / parent condition / dyn).
        return this;
    }

    private static bool IsBool(Type type) =>
        type == typeof(bool) || type == typeof(bool?);

    private Binding CreateBoolBinding(AvaloniaObject? anchor)
    {
        Anchor(anchor);

        var operand = new Operand();
        void Update() => operand.Value = Evaluate(null);
        Update();
        PropertyChanged += (_, _) => Update();

        return new Binding { Source = operand, Path = nameof(Operand.Value) };
    }

    /// <summary>
    /// The sentinel "everything changed" event is shared: operand bindings fire constantly
    /// during window resizes, and PropertyChangedEventArgs is immutable.
    /// </summary>
    private static readonly PropertyChangedEventArgs AllChanged = new(string.Empty);

    /// <summary>Raises PropertyChanged so every consumer (Match, bool bindings) re-evaluates.</summary>
    protected void RaiseChanged() =>
        PropertyChanged?.Invoke(this, AllChanged);

    /// <summary>
    /// Resolves Binding and dynamic-resource operands. With a live anchor (a control in the
    /// logical tree) RelativeSource bindings ({e:rw ...}) resolve against the anchor's tree
    /// and resource operands ({e:dyn Key}) are looked up there; without one (detached
    /// targets) only explicitly-sourced bindings resolve.
    ///
    /// Idempotent — the first anchor wins, so a shared resource condition evaluates
    /// against the tree of its first consumer. When that anchor leaves the logical tree,
    /// the operand bindings are released (see <see cref="Detach"/>) and the next consumer
    /// re-anchors the condition to its own tree.
    /// </summary>
    internal void Anchor(AvaloniaObject? anchor)
    {
        if (_anchored)
            return;

        // After a detach only a live anchor will do — a detached control cannot serve
        // operand bindings. Before the first anchor an unattached control is fine:
        // XAML creates elements before they enter the tree.
        if (_deadAnchor is not null && anchor is ILogical { IsAttachedToLogicalTree: false })
            return;
        _anchored = true;
        _anchor = anchor;
        _deadAnchor = null;

        foreach (var property in OperandProperties)
        {
            if (property.GetIndexParameters().Length > 0 || !property.CanWrite)
                continue;

            var value = property.GetValue(this);

            // Capture the unresolved operand, so a detach can restore it and the next
            // anchor can resolve it against its own tree.
            _originals.Add((property, value));

            // A dynamic-resource operand ({e:dyn Key}) resolves against the anchor's
            // resource scope. Note: DynamicResourceExtension derives from BindingBase in
            // Avalonia, so this must be checked before the plain Binding case.
            if (value is DynamicResourceExtension dynamicResource && anchor is IResourceHost host)
            {
                _live.Add(host.GetResourceObservable(dynamicResource.ResourceKey!)
                    .Subscribe(new AnonymousObserver<object?>(resourceValue =>
                    {
                        if (resourceValue == AvaloniaProperty.UnsetValue)
                            return;
                        AttachOperand(property, resourceValue, anchor);
                        RaiseChanged();
                    })));
            }
            else if (value is BindingBase binding)
            {
                if (anchor is null)
                {
                    // Detached (style setter or unknown target): explicitly-sourced
                    // bindings still work, RelativeSource ones cannot.
                    var operand = new Operand();
                    _live.Add(operand.Bind(Operand.ValueProperty, binding));
                    operand.PropertyChanged += (_, e) =>
                    {
                        if (e.Property != Operand.ValueProperty)
                            return;
                        property.SetValue(this, operand.Value);
                        RaiseChanged();
                    };
                    property.SetValue(this, operand.Value);
                }
                else
                {
                    // Anchored: the binding runs on the anchor itself (so FindAncestor
                    // resolves) and pushes its result into the operand through a
                    // private anchor-scoped slot.
                    var slot = ConditionCarrier.Slot(ConditionCarrier.TakeSlot(anchor));
                    _live.Add(anchor.Bind(slot, binding));
                    _live.Add(anchor.GetObservable(slot).Subscribe(new AnonymousObserver<object?>(bindingValue =>
                    {
                        if (bindingValue == AvaloniaProperty.UnsetValue)
                            return;
                        property.SetValue(this, bindingValue);
                        RaiseChanged();
                    })));
                }
            }
            else if (value is Condition nested)
            {
                AttachOperand(property, nested, anchor);
            }
        }

        // The operand bindings die with the anchor; release them when it leaves the
        // tree, so a closed page is not retained and the next consumer re-anchors.
        if (anchor is StyledElement element)
        {
            element.DetachedFromLogicalTree += OnAnchorDetached;
            _live.Add(new Disposable(() => element.DetachedFromLogicalTree -= OnAnchorDetached));
        }
    }

    private void OnAnchorDetached(object? sender, LogicalTreeAttachmentEventArgs e) => Detach();

    /// <summary>
    /// Releases the operand bindings anchored to a control that left the logical tree and
    /// restores the unresolved operands. The next consumer that arrives (Match on attach,
    /// dyn's LiveCondition, a setter binding) re-anchors the condition to its own tree;
    /// until then the condition evaluates as unsatisfied.
    /// </summary>
    private void Detach()
    {
        foreach (var disposable in _live)
            disposable.Dispose();
        _live.Clear();

        foreach (var (property, original) in _originals)
            property.SetValue(this, original);
        _originals.Clear();

        _deadAnchor = _anchor;
        _anchor = null;
        _anchored = false;

        // Consumers that are still alive re-anchor right here (their handlers run in
        // this event); consumers on the dead tree have already been unhooked by its
        // own teardown, and detached anchors are refused above.
        RaiseChanged();
    }

    /// <summary>Feeds a resolved operand (nested condition or plain value) into a property.</summary>
    private void AttachOperand(PropertyInfo property, object? value, AvaloniaObject? anchor)
    {
        if (value is Condition nested && anchor is not null)
        {
            nested.Anchor(anchor);
            // Re-raise nested changes so subscribers of this condition re-evaluate.
            // Unhooked on detach, so re-anchoring does not stack duplicate handlers.
            void Handler(object? sender, PropertyChangedEventArgs e) => RaiseChanged();
            nested.PropertyChanged += Handler;
            _live.Add(new Disposable(() => nested.PropertyChanged -= Handler));
        }

        property.SetValue(this, value);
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

/// <summary>
/// The shared evaluation core of the condition markups: operand classification,
/// recursive evaluation and the invariant-culture comparison behind every operator.
/// </summary>
internal static class Conditions
{
    /// <summary>An operand that has not been resolved yet (no live anchor ran its binding).</summary>
    public static bool IsPending(object? operand) =>
        operand is BindingBase or DynamicResourceExtension;

    /// <summary>
    /// True when there is nothing to compare: no Lhs was given and no subject is in scope
    /// (e.g. "{e:lt 600}" used standalone, or in a Match whose Value never arrived).
    /// </summary>
    public static bool IsMissing(object? lhs, object? subject) =>
        lhs is null && subject is null;

    public static bool Evaluate(object? operand, object? subject) => operand switch
    {
        ICondition condition => condition.Evaluate(subject),
        bool boolean => boolean,
        BindingBase or DynamicResourceExtension => false, // pending resolution — see Anchor
        null => false,
        _ => throw new ArgumentException(
            $"'{operand.GetType()}' is not a condition. Use a bool, a binding to bool, or one of the condition markups."),
    };

    public static int Compare(object? left, object? right)
    {
        if (left is null) return right is null ? 0 : -1;
        if (right is null) return 1;

        // Values arrive as text from XAML attributes, so anything that reads as a number
        // compares numerically ("75" vs 600, but also "75" vs "600") — invariant culture.
        if (TryAsNumber(left, out var leftNumber) && TryAsNumber(right, out var rightNumber))
            return leftNumber.CompareTo(rightNumber);

        if (left is string leftText && right is string rightText)
            return string.Compare(leftText, rightText, StringComparison.Ordinal);

        if (left is IComparable comparable &&
            (left.GetType().IsInstanceOfType(right) || right.GetType().IsInstanceOfType(left)))
            return comparable.CompareTo(right);

        throw new ArgumentException($"Cannot compare '{left.GetType()}' with '{right.GetType()}'.");
    }

    private static bool TryAsNumber(object? value, out double number)
    {
        switch (value)
        {
            case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return true;
            case string text:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            default:
                number = 0;
                return false;
        }
    }
}
