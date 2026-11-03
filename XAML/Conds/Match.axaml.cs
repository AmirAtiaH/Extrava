using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Metadata;

namespace Extrava.XAML;

/// <summary>
/// Shows the first Case whose condition matches Value, or Else when none does.
/// The selection re-evaluates whenever Value, a Case's Cond, or any nested condition operand changes.
/// </summary>
public class Match : TemplatedControl
{
    public static readonly StyledProperty<object?> ValueProperty =
        AvaloniaProperty.Register<Match, object?>(nameof(Value));

    public static readonly StyledProperty<Control?> SelectedCaseProperty =
        AvaloniaProperty.Register<Match, Control?>(nameof(SelectedCase));

    private readonly Dictionary<Case, Subscription> _subscriptions = new();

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

    private void OnCasesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (var child in e.NewItems.OfType<Case>())
                Subscribe(child);

        if (e.OldItems is not null)
            foreach (var child in e.OldItems.OfType<Case>())
                Unsubscribe(child);

        if (e.Action is NotifyCollectionChangedAction.Reset or NotifyCollectionChangedAction.Move)
            foreach (var stale in _subscriptions.Keys.Where(child => !Cases.Contains(child)).ToList())
                Unsubscribe(stale);

        UpdateSelection();
    }

    private void Subscribe(Case candidate)
    {
        if (_subscriptions.ContainsKey(candidate))
            return;

        _subscriptions[candidate] = new Subscription();
        candidate.PropertyChanged += OnCasePropertyChanged;
        TrackConditionTree(candidate);
    }

    private void Unsubscribe(Case candidate)
    {
        if (!_subscriptions.Remove(candidate, out var subscription))
            return;

        candidate.PropertyChanged -= OnCasePropertyChanged;

        foreach (var condition in subscription.Conditions)
            condition.PropertyChanged -= OnConditionPropertyChanged;
    }

    private void OnCasePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Case.WhenProperty && sender is Case candidate)
        {
            TrackConditionTree(candidate);
            UpdateSelection();
        }
    }

    private void OnConditionPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) =>
        UpdateSelection();

    /// <summary>Re-tracks a case's condition tree: unsubscribes the old one, subscribes the current one.</summary>
    private void TrackConditionTree(Case candidate)
    {
        if (!_subscriptions.TryGetValue(candidate, out var subscription))
            return;

        foreach (var tracked in subscription.Conditions)
            tracked.PropertyChanged -= OnConditionPropertyChanged;
        subscription.Conditions.Clear();

        if (candidate.When is AvaloniaObject root)
            Track(root, subscription.Conditions);
    }

    private void Track(AvaloniaObject node, List<AvaloniaObject> tracked)
    {
        node.PropertyChanged += OnConditionPropertyChanged;
        tracked.Add(node);

        foreach (var prop in node.GetType().GetProperties())
        {
            if (prop.GetIndexParameters().Length > 0)
                continue;

            if (prop.GetValue(node) is ICondition child && child is AvaloniaObject ao)
                Track(ao, tracked);
        }
    }

    private void UpdateSelection() =>
        SelectedCase = SelectCase();

    private Control? SelectCase()
    {
        foreach (var child in Cases)
            if (child is Case candidate && IsSatisfied(candidate))
                return candidate;

        return Cases.OfType<Else>().FirstOrDefault();
    }

    private bool IsSatisfied(Case candidate) => candidate.When switch
    {
        ICondition condition => condition.Evaluate(Value),
        bool boolean => boolean,
        _ => false,
    };

    private sealed class Subscription
    {
        public List<AvaloniaObject> Conditions { get; } = new();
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
