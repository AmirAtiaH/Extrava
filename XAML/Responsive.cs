#pragma warning disable CS8981 // lowercase class names are the markup syntax

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;

namespace Extrava.XAML;

/// <summary>Which bounds a responsive value measures, and which extent of them.</summary>
public enum ResponsiveSource
{
    RootWidth,  // TopLevel bounds.Width
    RootHeight, // TopLevel bounds.Height
    RootMin,    // smaller side of the TopLevel bounds  (CSS vmin)
    RootMax,    // larger side of the TopLevel bounds   (CSS vmax)

    NearWidth,  // nearest ancestor Control bounds.Width
    NearHeight, // nearest ancestor Control bounds.Height
    NearMin,    // smaller side of the nearest bounds
    NearMax,    // larger side of the nearest bounds
}

internal static class Responsive
{
    /// <summary>
    /// One-way binding to the chosen bounds, projected to <paramref name="percent"/> of the chosen extent.
    /// </summary>
    public static Binding Create(ResponsiveSource source, double percent) => new()
    {
        Path = nameof(Control.Bounds),
        Mode = BindingMode.OneWay,
        RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor)
        {
            AncestorType = IsNear(source) ? typeof(Control) : typeof(TopLevel),
        },
        Converter = new FuncValueConverter<Rect, double>(bounds => Project(source, bounds, percent)),
        FallbackValue = 0d,
    };

    private static bool IsNear(ResponsiveSource source) => source
        is ResponsiveSource.NearWidth or ResponsiveSource.NearHeight
        or ResponsiveSource.NearMin or ResponsiveSource.NearMax;

    private static double Project(ResponsiveSource source, Rect bounds, double percent)
    {
        var extent = source switch
        {
            ResponsiveSource.RootWidth  or ResponsiveSource.NearWidth  => bounds.Width,
            ResponsiveSource.RootHeight or ResponsiveSource.NearHeight => bounds.Height,
            ResponsiveSource.RootMin    or ResponsiveSource.NearMin    => Math.Min(bounds.Width, bounds.Height),
            _                                                          => Math.Max(bounds.Width, bounds.Height),
        };

        return extent * percent / 100;
    }
}

/// <summary>Base of the responsive percentage extensions. Value is a percentage (0–100).</summary>
public abstract class ResponsiveExtension(ResponsiveSource source) : MarkupExtension
{
    public double Value { get; set; } = 1d;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Responsive.Create(source, Value);
}

// root — the TopLevel (window) the control lives in.

/// <summary>Percentage of the window width (like CSS vw): <c>Width="{rw 50}"</c> = half the window.</summary>
public class rw : ResponsiveExtension
{
    public rw() : base(ResponsiveSource.RootWidth) { }
    public rw(double value) : base(ResponsiveSource.RootWidth) => Value = value;
}

/// <summary>Percentage of the window height (like CSS vh).</summary>
public class rh : ResponsiveExtension
{
    public rh() : base(ResponsiveSource.RootHeight) { }
    public rh(double value) : base(ResponsiveSource.RootHeight) => Value = value;
}

/// <summary>Percentage of the window's smaller side (like CSS vmin).</summary>
public class rmin : ResponsiveExtension
{
    public rmin() : base(ResponsiveSource.RootMin) { }
    public rmin(double value) : base(ResponsiveSource.RootMin) => Value = value;
}

/// <summary>Percentage of the window's larger side (like CSS vmax).</summary>
public class rmax : ResponsiveExtension
{
    public rmax() : base(ResponsiveSource.RootMax) { }
    public rmax(double value) : base(ResponsiveSource.RootMax) => Value = value;
}

// near — the nearest ancestor Control.

/// <summary>Percentage of the nearest ancestor Control's width.</summary>
public class nw : ResponsiveExtension
{
    public nw() : base(ResponsiveSource.NearWidth) { }
    public nw(double value) : base(ResponsiveSource.NearWidth) => Value = value;
}

/// <summary>Percentage of the nearest ancestor Control's height.</summary>
public class nh : ResponsiveExtension
{
    public nh() : base(ResponsiveSource.NearHeight) { }
    public nh(double value) : base(ResponsiveSource.NearHeight) => Value = value;
}

/// <summary>Percentage of the nearest ancestor's smaller side.</summary>
public class nmin : ResponsiveExtension
{
    public nmin() : base(ResponsiveSource.NearMin) { }
    public nmin(double value) : base(ResponsiveSource.NearMin) => Value = value;
}

/// <summary>Percentage of the nearest ancestor's larger side.</summary>
public class nmax : ResponsiveExtension
{
    public nmax() : base(ResponsiveSource.NearMax) { }
    public nmax(double value) : base(ResponsiveSource.NearMax) => Value = value;
}