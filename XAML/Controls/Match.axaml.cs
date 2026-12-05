using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Metadata;

namespace Extrava.XAML;

/// <summary>
/// Shows the first Case whose condition matches Value, or Else when none does.
///
/// Value is the "subject" every condition in scope inherits: a When like
/// <c>{e:lt 600}</c> (no left side) compares <c>Match.Value &lt; 600</c>, and and/or/not
/// pass the subject down to their nested conditions. Cases may also be fully
/// self-contained (<c>When="{e:lt {e:rw 100}, 600}"</c>) and Value may be omitted
/// entirely — both patterns can be mixed, and the same operators also work standalone
/// on any bool property (e.g. <c>IsVisible="{e:lt {e:rw 100}, 600}"</c>).
///
/// The selection re-evaluates whenever Value, a Case's When, or any nested condition
/// operand changes. When attached, each case's When node (condition, dynamic
/// resource, or bool) is resolved against this control, so operand bindings
/// ({e:rw ...}) and resource operands ({e:dyn Key}) go live and push updates.
/// </summary>
public class Match : TemplatedControl
{
    public static readonly StyledProperty<object?> ValueProperty =
        AvaloniaProperty.Register<Match, object?>(nameof(Value));

    public static readonly StyledProperty<Control?> SelectedCaseProperty =
        AvaloniaProperty.Register<Match, Control?>(nameof(SelectedCase));

    private readonly Dictionary<Case, Subscription> _subscriptions = new();
    private readonly Dictionary<Case, object?> _resolvedWhen = new();
    private bool _attached;

    [Content]
    public AvaloniaList<Control> Cases { get; } = new();

    public object? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Control? SelectedCase
    {
        get => GetValue(SelectedCaseProperty);
        private set => SetValue(SelectedCaseProperty, value);
    }

    public Match()
    {
        Cases.CollectionChanged += OnCasesChanged;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ValueProperty)
            UpdateSelection();
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        _attached = true;

        foreach (var candidate in Cases.OfType<Case>())
            ResolveWhen(candidate);
    }

    protected override void OnDetachedFromLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromLogicalTree(e);
        _attached = false;

        // Drop the When resolutions: their change handlers hold this control, and a
        // shared resource condition must not retain a page that left the tree.
        // OnAttachedToLogicalTree re-resolves on every (re)attach.
        foreach (var subscription in _subscriptions.Values)
            subscription.ClearResolution();
        _resolvedWhen.Clear();
    }

    private void OnCasesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (var child in e.NewItems.OfType<Case>())
            {
                Subscribe(child);
                if (_attached)
                    ResolveWhen(child);
            }

        if (e.OldItems is not null)
            foreach (var child in e.OldItems.OfType<Case>())
                Unsubscribe(child);

        if (e.Action is NotifyCollectionChangedAction.Reset or NotifyCollectionChangedAction.Move)
        {
            var live = new HashSet<Case>(Cases.OfType<Case>());
            foreach (var stale in _subscriptions.Keys.Where(stale => !live.Contains(stale)).ToList())
                Unsubscribe(stale);
        }

        UpdateSelection();
    }

    private void Subscribe(Case candidate)
    {
        if (_subscriptions.ContainsKey(candidate))
            return;

        _subscriptions[candidate] = new Subscription();
        candidate.PropertyChanged += OnCasePropertyChanged;
    }

    private void Unsubscribe(Case candidate)
    {
        if (!_subscriptions.Remove(candidate, out var subscription))
            return;

        candidate.PropertyChanged -= OnCasePropertyChanged;
        subscription.Dispose();
        _resolvedWhen.Remove(candidate);
    }

    private void OnCasePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Case.WhenProperty || sender is not Case candidate)
            return;

        if (_subscriptions.TryGetValue(candidate, out var subscription))
        {
            subscription.ClearResolution();
            _resolvedWhen.Remove(candidate);
            if (_attached)
                ResolveWhen(candidate);
        }

        UpdateSelection();
    }

    /// <summary>Resolves a case's When against this control and re-evaluates on every change of it.</summary>
    private void ResolveWhen(Case candidate)
    {
        if (!_subscriptions.TryGetValue(candidate, out var subscription))
            return;

        // AttachedToLogicalTree fires on every re-attach (reparenting); dropping the old
        // resolution would stack change handlers and duplicate every later evaluation.
        subscription.ClearResolution();
        subscription.Resolution = ConditionResolution.Resolve(
            candidate.When, this,
            value => { _resolvedWhen[candidate] = value; UpdateSelection(); });
    }

    private void UpdateSelection() =>
        SelectedCase = SelectCase();

    private Control? SelectCase()
    {
        // No LINQ here: this runs on every operand change, and resize storms call it
        // per frame — enumerators would allocate each time.
        Else? fallback = null;
        foreach (var child in Cases)
        {
            if (child is Case candidate && IsSatisfied(candidate))
                return candidate;

            if (child is Else elseCase)
                fallback ??= elseCase;
        }

        return fallback;
    }

    private bool IsSatisfied(Case candidate)
    {
        var when = _resolvedWhen.TryGetValue(candidate, out var resolved) ? resolved : candidate.When;
        return when switch
        {
            ICondition condition => condition.Evaluate(Value),
            bool boolean => boolean,
            _ => false,
        };
    }

    private sealed class Subscription : IDisposable
    {
        public IDisposable? Resolution { get; set; }

        public void ClearResolution()
        {
            Resolution?.Dispose();
            Resolution = null;
        }

        public void Dispose() => ClearResolution();
    }
}

public class Case : ContentControl
{
    public static readonly StyledProperty<object?> WhenProperty =
        AvaloniaProperty.Register<Case, object?>(nameof(When));

    public object? When
    {
        get => GetValue(WhenProperty);
        set => SetValue(WhenProperty, value);
    }
}

public class Else : ContentControl
{
}
