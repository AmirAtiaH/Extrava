using System;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Extrava.XAML;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

/// <summary>
/// Tests loading Assets/SetterUsage.axaml — conditions in style setters. A setter value
/// is instanced once per styled control, so the condition anchors to each target when
/// the style applies: FindAncestor operands ({e:rw ...}) resolve there, and resource
/// conditions ({e:dyn Key}) update live.
/// </summary>
public class SetterFacts
{
    private sealed record Usage(Panel Root, Border One, Border Two, Border Mobile, Border Subjectless);

    private static Usage Load()
    {
        var root = (Panel)AvaloniaXamlLoader.Load(new Uri("avares://Extrava.Tests/Assets/SetterUsage.axaml"));

        return new Usage(
            root,
            Child<Border>(root, "FlaggedOne"),
            Child<Border>(root, "FlaggedTwo"),
            Child<Border>(root, "MobileOnly"),
            Child<Border>(root, "Subjectless"));
    }

    private static T Child<T>(Panel root, string name) where T : Control
    {
        foreach (var child in root.Children)
            if (child is T typed && typed.Name == name)
                return typed;

        throw new InvalidOperationException($"'{name}' not found in SetterUsage.axaml");
    }

    [AvaloniaFact]
    public void Setter_Condition_Tracks_The_Window_On_Every_Target()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 700);

        // 800 < 600 is false — on every styled control.
        Assert.False(usage.One.IsVisible);
        Assert.False(usage.Two.IsVisible);

        Resize(window, 500, 400);

        // 500 < 600 — the setter value re-evaluates per target, no re-anchoring needed.
        Assert.True(usage.One.IsVisible);
        Assert.True(usage.Two.IsVisible);
    }

    [AvaloniaFact]
    public void Setter_Dyn_Resource_Condition_Tracks_The_Window()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 700);

        // IsMobile: rmin(800, 700) = 700 < 600 is false.
        Assert.False(usage.Mobile.IsVisible);

        Resize(window, 500, 400);

        // rmin(500, 400) = 400 < 600 — the resource condition went live.
        Assert.True(usage.Mobile.IsVisible);
    }

    [AvaloniaFact]
    public void Subjectless_Condition_In_A_Setter_Stays_Unsatisfied()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 500, height: 400);

        // Setters have no subject (no Match.Value in scope): "{e:lt 600}" compares
        // nothing, so it is unsatisfied rather than comparing null.
        Assert.False(usage.Subjectless.IsVisible);
    }
}
