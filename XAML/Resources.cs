#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using Avalonia;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;

namespace Extrava.XAML;

public class dyn : MarkupExtension
{
    public object? ResourceKey { get; set; }

    public dyn() { }
    public dyn(object resourceKey) => ResourceKey = resourceKey;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(ResourceKey);

        var target = serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget provider
            ? provider
            : null;
        var property = target?.TargetProperty as AvaloniaProperty;

        // A bool property (e.g. IsVisible="{e:dyn IsMobile}") gets a live binding over the
        // resource: condition resources are anchored to the target control and re-evaluated
        // whenever their operands change.
        if (target?.TargetObject is StyledElement element &&
            property is not null &&
            (property.PropertyType == typeof(bool) || property.PropertyType == typeof(bool?)))
            return new Binding { Source = new LiveCondition(element, ResourceKey), Path = nameof(LiveCondition.Value) };

        // A bool style setter: the value is instanced once per styled control, so the
        // resource condition is anchored to each target when the style applies.
        if (target?.TargetObject is Setter setter &&
            setter.Property is { } setterProperty &&
            (setterProperty.PropertyType == typeof(bool) || setterProperty.PropertyType == typeof(bool?)))
            return SetterBinding.Create(new DynamicResourceExtension(ResourceKey));

        // Inside another condition (object slot): return the raw extension so the parent
        // condition can resolve it later against a live anchor (see Condition.Anchor).
        if (target?.TargetObject is Condition)
            return new DynamicResourceExtension(ResourceKey);

        return new DynamicResourceExtension(ResourceKey).ProvideValue(serviceProvider);
    }

    /// <summary>
    /// Mirrors a (possibly conditional) resource as a live bool. Releases its
    /// subscriptions when the element leaves the tree (a closed page must not be
    /// retained by a shared resource condition) and re-resolves when it comes back
    /// (reparenting, virtualization).
    /// </summary>
    private sealed class LiveCondition : AvaloniaObject
    {
        public static readonly StyledProperty<bool> ValueProperty =
            AvaloniaProperty.Register<LiveCondition, bool>(nameof(Value));

        public bool Value
        {
            get => GetValue(ValueProperty);
            private set => SetValue(ValueProperty, value);
        }

        private readonly StyledElement _anchor;
        private readonly object _key;
        private IDisposable? _subscription;

        public LiveCondition(StyledElement anchor, object key)
        {
            _anchor = anchor;
            _key = key;
            _subscription = Resolve();

            _anchor.DetachedFromLogicalTree += OnDetached;
            _anchor.AttachedToLogicalTree += OnAttached;
        }

        private void OnAttached(object? sender, LogicalTreeAttachmentEventArgs e)
        {
            if (_subscription is null)
                _subscription = Resolve();
        }

        private void OnDetached(object? sender, LogicalTreeAttachmentEventArgs e)
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private IDisposable Resolve() => ConditionResolution.Resolve(
            new DynamicResourceExtension(_key), _anchor,
            value => Value = value switch
            {
                Condition condition => condition.Evaluate(null),
                bool boolean => boolean,
                _ => false,
            });
    }
}

public class sta : MarkupExtension
{
    public object? ResourceKey { get; set; }

    public sta() { }
    public sta(object resourceKey) => ResourceKey = resourceKey;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(ResourceKey);
        return new StaticResourceExtension(ResourceKey).ProvideValue(serviceProvider)!;
    }
}
