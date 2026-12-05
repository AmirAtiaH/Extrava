using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Extrava.XAML;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

public class ResponsiveFacts
{
    [AvaloniaFact]
    public void rw_Binds_To_Percent_Of_Window_Width_And_Tracks_Resize()
    {
        var control = new Border();
        control.Bind(Layoutable.WidthProperty, Binding(new rw(50), control, Layoutable.WidthProperty));

        var window = ShowWindow(control, width: 800, height: 600);
        Assert.Equal(400, control.Width);

        Resize(window, 1000, 600);
        Assert.Equal(500, control.Width);
    }

    [AvaloniaFact]
    public void rh_Binds_To_Percent_Of_Window_Height()
    {
        var control = new Border();
        control.Bind(Layoutable.HeightProperty, Binding(new rh(25), control, Layoutable.HeightProperty));

        var window = ShowWindow(control, width: 800, height: 600);
        Assert.Equal(150, control.Height);
    }

    [AvaloniaFact]
    public void rmin_Uses_The_Smaller_Side()
    {
        var control = new Border();
        control.Bind(Layoutable.WidthProperty, Binding(new rmin(100), control, Layoutable.WidthProperty));

        var window = ShowWindow(control, width: 800, height: 600);
        Assert.Equal(600, control.Width); // min(800, 600) * 100%
    }

    [AvaloniaFact]
    public void nw_Binds_To_The_Nearest_Ancestor_Panel()
    {
        var control = new Border();
        control.Bind(Layoutable.WidthProperty, Binding(new nw(50), control, Layoutable.WidthProperty));

        var parent = new Panel { Width = 400, Height = 400, HorizontalAlignment = HorizontalAlignment.Left, Children = { control } };
        ShowWindow(parent);

        Assert.Equal(200, control.Width); // 50% of the nearest ancestor panel's width
    }
}

public class MatchFacts
{
    [AvaloniaFact]
    public void Match_Selects_By_Value()
    {
        var match = new Match { Value = 45 };
        var small = new Case { When = new lt(30), Content = "small" };
        var medium = new Case { When = new and(new gte(30), new lt(60)), Content = "medium" };
        var big = new Else { Content = "big" };
        match.Cases.Add(small);
        match.Cases.Add(medium);
        match.Cases.Add(big);

        Assert.Equal(medium, match.SelectedCase);
    }

    [AvaloniaFact]
    public void Match_Reevaluates_When_Value_Binding_Changes()
    {
        var match = new Match();
        match.Bind(Match.ValueProperty, Binding(new rw(100), match, Match.ValueProperty));

        var mobile = new Case { When = new lt(600), Content = "mobile" };
        var desktop = new Else { Content = "desktop" };
        match.Cases.Add(mobile);
        match.Cases.Add(desktop);

        var window = ShowWindow(match, width: 800, height: 600);
        Assert.Equal(desktop, match.SelectedCase);

        Resize(window, 500, 400);
        Assert.Equal(mobile, match.SelectedCase);
    }

    /// <summary>
    /// The flagship regression test: a When whose operand is its own responsive binding
    /// ({e:lt {e:rw 100}, 600}) must track the window even though Match.Value never changes.
    /// Before the anchor fix the operand binding ran on a detached object and fell back,
    /// freezing the selection.
    /// </summary>
    [AvaloniaFact]
    public void Match_Reevaluates_When_Condition_Operand_Binding_Resizes()
    {
        var match = new Match { Value = "constant" };
        var mobile = new Case { Content = "mobile" };
        mobile.When = new lt { Lhs = Binding(new rw(100), match, Match.ValueProperty), Rhs = 600 };
        var desktop = new Else { Content = "desktop" };
        match.Cases.Add(mobile);
        match.Cases.Add(desktop);

        var window = ShowWindow(match, width: 800, height: 600);
        Assert.Equal(desktop, match.SelectedCase); // 800 < 600 is false

        Resize(window, 500, 400);
        Assert.Equal(mobile, match.SelectedCase); // 500 < 600
    }

    [AvaloniaFact]
    public void Match_Unresolved_Operands_Are_Unsatisfied_Instead_Of_Throwing()
    {
        var match = new Match { Value = "x" };
        var pending = new Case { Content = "pending" };
        pending.When = new lt { Lhs = new Binding("Never"), Rhs = 600 }; // never resolves
        var fallback = new Else { Content = "fallback" };
        match.Cases.Add(pending);
        match.Cases.Add(fallback);

        ShowWindow(match);
        Assert.Equal(fallback, match.SelectedCase);
    }
}

public class ConditionResourceFacts
{
    [AvaloniaFact]
    public void dyn_On_Bool_Property_Evaluates_A_Condition_Resource_Live()
    {
        var panel = new Panel();
        var condition = new lt { Rhs = 600 };
        condition.Lhs = Binding(new rw(100), panel, Layoutable.WidthProperty);
        panel.Resources.Add("IsMobile", condition);

        var border = new Border();
        border.Bind(Visual.IsVisibleProperty, Binding(new dyn("IsMobile"), border, Visual.IsVisibleProperty));
        panel.Children.Add(border);

        var window = ShowWindow(panel, width: 800, height: 600);
        Assert.False(border.IsVisible); // 800 < 600 is false

        Resize(window, 500, 400);
        Assert.True(border.IsVisible); // 500 < 600
    }

    /// <summary>Uses the theme's own Conditions.axaml dictionary (IsMobile = rmin 100 &lt; 600).</summary>
    [AvaloniaFact]
    public void dyn_Resolves_The_BuiltIn_Device_State_Conditions()
    {
        var border = new Border();
        border.Bind(Visual.IsVisibleProperty, Binding(new dyn("IsMobile"), border, Visual.IsVisibleProperty));

        var window = ShowWindow(border, width: 800, height: 600);
        Assert.False(border.IsVisible); // rmin = 600, not < 600

        Resize(window, 500, 400);
        Assert.True(border.IsVisible); // rmin = 400 < 600
    }

    [AvaloniaFact]
    public void Nested_Condition_Operands_Combine_Live()
    {
        var panel = new Panel();
        var isNarrow = new lt { Rhs = 600 };
        isNarrow.Lhs = Binding(new rw(100), panel, Layoutable.WidthProperty);
        panel.Resources.Add("IsNarrow", isNarrow);
        panel.Resources.Add("IsWide", new not { Cond = new DynamicResourceExtension("IsNarrow") }); // what {e:dyn IsNarrow} becomes in XAML

        var border = new Border();
        border.Bind(Visual.IsVisibleProperty, Binding(new dyn("IsWide"), border, Visual.IsVisibleProperty));
        panel.Children.Add(border);

        var window = ShowWindow(panel, width: 800, height: 600);
        Assert.True(border.IsVisible); // wide

        Resize(window, 500, 400);
        Assert.False(border.IsVisible); // narrow
    }

    /// <summary>
    /// On a value property {e:dyn Key} is DynamicResource under a short name: any value
    /// type resolves live — a resource change pushes through to the target.
    /// </summary>
    [AvaloniaFact]
    public void dyn_On_A_Value_Property_Behaves_Like_DynamicResource()
    {
        var border = new Border();
        border.Resources.Add("TestBrush", new SolidColorBrush(Colors.Red));
        border.Bind(Border.BackgroundProperty, Binding(new dyn("TestBrush"), border, Border.BackgroundProperty));

        ShowWindow(border);
        var red = Assert.IsType<SolidColorBrush>(border.Background);
        Assert.Equal(Colors.Red, red.Color);

        border.Resources["TestBrush"] = new SolidColorBrush(Colors.Green);
        Dispatcher.UIThread.RunJobs();
        var green = Assert.IsType<SolidColorBrush>(border.Background);
        Assert.Equal(Colors.Green, green.Color);
    }
}

public class ScaleFacts
{
    [AvaloniaFact]
    public void rem_Scales_By_The_Theme_Rem_And_Tracks_Changes()
    {
        var control = new Border();
        control.Bind(Layoutable.WidthProperty, Binding(new rem(2), control, Layoutable.WidthProperty));

        var window = ShowWindow(control);
        Assert.Equal(32, control.Width); // 2 * 16

        ExtravaTheme.SetREM(8);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(16, control.Width); // 2 * 8
    }

    [AvaloniaFact]
    public void rem_Supports_Vector_Targets()
    {
        var control = new Border();
        control.Bind(Border.PaddingProperty, Binding(new rem(1, 2), control, Border.PaddingProperty));

        ShowWindow(control);
        Assert.Equal(new Thickness(16, 32, 16, 32), control.Padding);
    }

    [AvaloniaFact]
    public void nem_Scales_Padding_By_The_Inherited_Font_Size()
    {
        var control = new Border();
        control.Bind(Border.PaddingProperty, Binding(new nem(1, 0.5), control, Border.PaddingProperty));

        var parent = new ContentControl { FontSize = 20, Content = control };
        ShowWindow(parent);

        Assert.Equal(new Thickness(20, 10, 20, 10), control.Padding);
    }

    [AvaloniaFact]
    public void nem_On_FontSize_Scales_Against_The_Parent_Font_Size()
    {
        var control = new TextBlock();
        control.Bind(TextBlock.FontSizeProperty, Binding(new nem(1.5), control, TextBlock.FontSizeProperty));

        var parent = new ContentControl { FontSize = 20, Content = control };
        ShowWindow(parent);

        Assert.Equal(30, control.FontSize); // 1.5 * parent's 20, CSS em
    }
}

public class ThemeFacts
{
    [AvaloniaFact]
    public void Theme_Is_Loaded_With_Default_Rem()
    {
        Assert.NotNull(ExtravaTheme.Current);
        Assert.Equal(16, ExtravaTheme.GetREM());
    }

    [AvaloniaFact]
    public void Theme_Exposes_Device_State_Conditions()
    {
        var theme = Assert.IsType<ExtravaTheme>(ExtravaTheme.Current);
        Assert.True(theme.TryGetResource("IsMobile", ThemeVariant.Default, out _));
        Assert.True(theme.TryGetResource("IsTablet", ThemeVariant.Default, out _));
        Assert.True(theme.TryGetResource("IsLaptop", ThemeVariant.Default, out _));
    }
}
