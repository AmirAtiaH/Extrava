using System;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Extrava.XAML;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

/// <summary>
/// Tests loading Assets/MatchUsage.axaml — the compiled-XAML paths for both usage
/// styles: a shared Match.Value subject, and fully self-contained conditions.
/// </summary>
public class CompiledXamlFacts
{
    private sealed record Usage(Panel Root, Match Subject, Match Variadic, Match Self, Border Banner);

    private static Usage Load()
    {
        var root = (Panel)AvaloniaXamlLoader.Load(new Uri("avares://Extrava.Tests/Assets/MatchUsage.axaml"));

        var subject = Child<Match>(root, "SubjectMatch");
        var variadic = Child<Match>(root, "VariadicMatch");
        var self = Child<Match>(root, "SelfMatch");
        var banner = Child<Border>(root, "MobileBanner");

        return new Usage(root, subject, variadic, self, banner);
    }

    private static T Child<T>(Panel root, string name) where T : Control
    {
        foreach (var child in root.Children)
            if (child is T typed && typed.Name == name)
                return typed;

        throw new InvalidOperationException($"'{name}' not found in MatchUsage.axaml");
    }

    private static string? Text(Match match) =>
        match.SelectedCase is ContentControl selected ? selected.Content as string : null;

    [AvaloniaFact]
    public void Subject_Value_Flows_Into_Operators_Without_A_Left_Side()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 600);

        // Value = 75: and(lt 1024, gte 600) is false, lt 600 is true.
        Assert.Equal("mobile", Text(usage.Subject));
    }

    [AvaloniaFact]
    public void Variadic_And_Takes_More_Than_Two_Operands()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 600);

        // Value = 75: gte 30, lt 90 and neq 42 all hold.
        Assert.Equal("in-range", Text(usage.Variadic));
    }

    [AvaloniaFact]
    public void Self_Contained_Cases_Track_The_Window_Without_A_Value()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 600);

        Assert.Equal("desktop", Text(usage.Self)); // 800 < 600 is false

        Resize(window, 500, 400);
        Assert.Equal("mobile", Text(usage.Self)); // 500 < 600
    }

    [AvaloniaFact]
    public void Standalone_Bool_Operator_Tracks_The_Window()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 800, height: 600);

        Assert.False(usage.Banner.IsVisible); // 800 < 600 is false

        Resize(window, 500, 400);
        Assert.True(usage.Banner.IsVisible); // 500 < 600
    }

    [AvaloniaFact]
    public void Subjectless_Comparison_Is_Unsatisfied_Instead_Of_Comparing_Null()
    {
        var match = new Match(); // no Value — no subject in scope
        var noLhs = new Case { When = new lt(600), Content = "no-lhs" };
        var fallback = new Else { Content = "fallback" };
        match.Cases.Add(noLhs);
        match.Cases.Add(fallback);

        ShowWindow(match);
        Assert.Equal(fallback, match.SelectedCase); // used to be true: null < 600
    }

    [AvaloniaFact]
    public void Null_Value_Subject_Is_Also_Unsatisfied()
    {
        var match = new Match { Value = null };
        var noLhs = new Case { When = new lt(600), Content = "no-lhs" };
        var fallback = new Else { Content = "fallback" };
        match.Cases.Add(noLhs);
        match.Cases.Add(fallback);

        ShowWindow(match);
        Assert.Equal(fallback, match.SelectedCase);
    }
}
