using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Reactive;
using Avalonia.Styling;

namespace Extrava.XAML;

// How unresolved conditions reach a live anchor. The three services here share one job:
// running a condition's operand bindings on a real control in the logical tree and
// re-pushing the result whenever it changes.

/// <summary>
/// Private, anchor-scoped slots that let conditions run their operand bindings on a real
/// control in the tree (a detached object cannot resolve FindAncestor bindings).
/// </summary>
internal sealed class ConditionCarrier
{
    private ConditionCarrier() { }

    private static readonly ConcurrentDictionary<int, AttachedProperty<object?>> Slots = new();

    private static readonly AttachedProperty<int> NextSlotProperty =
        AvaloniaProperty.RegisterAttached<ConditionCarrier, AvaloniaObject, int>("NextSlot");

    public static int TakeSlot(AvaloniaObject anchor)
    {
        var next = anchor.GetValue(NextSlotProperty);
        anchor.SetValue(NextSlotProperty, checked(next + 1));
        return next;
    }

    public static AttachedProperty<object?> Slot(int index)
    {
        // AVP1001: registration happens on first use rather than in a static initializer.
        // That is deliberate — the number of slots is data-driven (one per bound operand
        // across all anchors, bounded by the largest condition tree ever anchored) and the
        // registry is a process-wide cache of small objects.
#pragma warning disable AVP1001
        return Slots.GetOrAdd(index, static i =>
            AvaloniaProperty.RegisterAttached<ConditionCarrier, AvaloniaObject, object?>("Operand" + i));
#pragma warning restore AVP1001
    }
}

/// <summary>
/// The live bool a style setter shows. A setter value is instanced once per styled
/// control, so the condition cannot be anchored at markup time — the returned
/// MultiBinding receives the styled control itself (a pathless Self binding),
/// anchors the condition to it, and re-pushes whenever the condition changes.
/// </summary>
internal static class SetterBinding
{
    public static MultiBinding Create(object? node)
    {
        var signal = new Signal(node);
        return new MultiBinding
        {
            Bindings =
            {
                // values[0]: the styled control. values[1]: the current evaluation —
                // its change re-runs the converter.
                new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.Self) },
                new Binding { Source = signal, Path = nameof(Signal.Value) },
            },
            Converter = new Converter(signal),
            Mode = BindingMode.OneWay,
        };
    }

    /// <summary>
    /// Mirrors a when-node (condition, dynamic resource, or bool) as a live bool,
    /// resolved against the first styled target when the style applies. If that
    /// target's tree goes away, the next converter run re-anchors the condition.
    /// </summary>
    private sealed class Signal : AvaloniaObject
    {
        public static readonly StyledProperty<bool> ValueProperty =
            AvaloniaProperty.Register<Signal, bool>(nameof(Value));

        public bool Value
        {
            get => GetValue(ValueProperty);
            private set => SetValue(ValueProperty, value);
        }

        private readonly object? _node;
        private IDisposable? _subscription;

        public Signal(object? node) => _node = node;

        public void EnsureAnchored(StyledElement target)
        {
            // No-op while anchored; re-anchors the condition when the previous
            // anchor left the tree.
            if (_node is Condition condition)
                condition.Anchor(target);

            if (_subscription is not null)
                return;

            _subscription = ConditionResolution.Resolve(_node, target, node => Value = Satisfied(node));
            Value = Satisfied(_node);
        }

        private static bool Satisfied(object? node) => node switch
        {
            ICondition condition => condition.Evaluate(null),
            bool boolean => boolean,
            _ => false,
        };
    }

    private sealed class Converter(Signal signal) : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count == 2 && values[0] is StyledElement target)
            {
                signal.EnsureAnchored(target);
                return signal.Value;
            }

            return false; // no styled control in scope — unsatisfied
        }
    }
}

/// <summary>
/// Resolves a "when" node (condition, dynamic resource, or plain value) against a live
/// anchor and pushes every resolved value — and every later change of it — to the
/// resolved callback.
/// </summary>
internal static class ConditionResolution

{
    public static IDisposable Resolve(object? node, AvaloniaObject anchor, Action<object?> resolved)
    {
        switch (node)
        {
            case Condition condition:
                condition.Anchor(anchor);
                void Handler(object? sender, PropertyChangedEventArgs e)
                {
                    // Re-anchor in case the previous anchor's tree went away: a no-op
                    // while anchored, refused when this anchor itself is detached.
                    condition.Anchor(anchor);
                    resolved(condition);
                }
                condition.PropertyChanged += Handler;
                return new Disposable(() => condition.PropertyChanged -= Handler);

            case DynamicResourceExtension dynamicResource when anchor is IResourceHost host:
                var composite = new CompositeDisposable();
                composite.Add(host.GetResourceObservable(dynamicResource.ResourceKey!)
                    .Subscribe(new AnonymousObserver<object?>(value =>
                    {
                        if (value == AvaloniaProperty.UnsetValue)
                            return;
                        if (value is Condition condition)
                            composite.Add(Resolve(condition, anchor, resolved));
                        resolved(value);
                    })));
                return composite;

            default:
                resolved(node);
                return Disposable.Empty;
        }
    }
}

internal sealed class Disposable(Action dispose) : IDisposable
{
    public static readonly Disposable Empty = new(static () => { });

    public void Dispose() => dispose();
}

internal sealed class CompositeDisposable : IDisposable
{
    private readonly List<IDisposable> _items = new();

    public void Add(IDisposable item) => _items.Add(item);

    public void Dispose()
    {
        foreach (var item in _items)
            item.Dispose();
        _items.Clear();
    }
}
