#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Extrava.XAML;

public class dyn : MarkupExtension
{
    public object? ResourceKey { get; set; }

    public dyn() { }
    public dyn(object resourceKey) => ResourceKey = resourceKey;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(ResourceKey);
        return new DynamicResourceExtension(ResourceKey).ProvideValue(serviceProvider);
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