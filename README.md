# Extrava

Responsive XAML for Avalonia.

CSS spent decades teaching the web how layouts answer their environment — `rem` and `em`
sizing, viewport units, media queries, `clamp()`. Extrava brings that vocabulary to
Avalonia as markup extensions: `{e:rem 1.5}`, `{e:rw 50}`, `{e:clamp 12, {e:rw 3}, 40}`,
plus a `Match` / `Case` / `Else` conditional switch driven by comparison operators.
A window resize flows through all of it without a line of code-behind.

Built on Avalonia 12 / .NET 10. Every markup on this page is covered by the headless
test suite (40 tests, no build warnings).

## Getting started

Add the theme to your `App.xaml` — it brings the root font size, the device-state
conditions and the `Match` control themes:

```xml
<Application xmlns="https://github.com/avaloniaui"
             xmlns:extrava="using:Extrava">
  <Application.Styles>
    <extrava:ExtravaTheme />
  </Application.Styles>
</Application>
```

Until the package is published, reference the `Extrava.csproj` project directly.
The markups live in `Extrava.XAML`, usually mapped to `e`:

```xml
<Panel xmlns="https://github.com/avaloniaui"
       xmlns:e="using:Extrava.XAML">
```

## Units

| Markup | CSS | Meaning |
| --- | --- | --- |
| `{e:rem 1.5}` | `1.5rem` | 1.5 × the theme's root font size (`ExtravaTheme.REM`, default 16) |
| `{e:nem .8}` | `.8em` | .8 × the inherited font size |
| `{e:rw 50}` | `50vw` | 50 % of the window width |
| `{e:rh 10}` | `10vh` | 10 % of the window height |
| `{e:rmin 30}` | `30vmin` | 30 % of the window's smaller side |
| `{e:rmax 30}` | `30vmax` | 30 % of the window's larger side |
| `{e:nw 50}` | — | 50 % of the nearest ancestor control's width |
| `{e:nh}`, `{e:nmin}`, `{e:nmax}` | — | the same, for the ancestor's height / smaller / larger side |

Units take one number, or a horizontal/vertical pair, or four sides:

```xml
<TextBlock FontSize="{e:rem 1.5}" />
<Border Padding="{e:rem 1, .5}" CornerRadius="{e:rem .2}" />  <!-- h 1, v .5 -->
```

`rem` and `nem` also work on `Thickness` and `CornerRadius`; the `n…` family measures
the nearest ancestor instead of the window — the closest thing to a container query in
the box today.

## Values: min, max, clamp

```xml
<TextBlock FontSize="{e:clamp 12, {e:rw 3}, 40}" />   <!-- fluid type -->
<Border Width="{e:min {e:rw 60}, 300}" />             <!-- fluid, capped -->
```

- `min(a, b[, c])` / `max(a, b[, c])` — smallest / largest operand, CSS semantics.
- `clamp(min, val, max)` — `val` limited to `[min, max]`; like CSS, `min` wins when
  `max < min`.
- Operands can be plain numbers, any unit, or nested value ops. All-constant operands
  fold at load time into a single number, no binding at all.
- Scalar numeric targets (`Width`, `Height`, `FontSize`, `Opacity` …).

## Conditions

The operators: `lt` `lte` `gt` `gte` `eq` `neq` `isnull` `issome` and the logic
`and` `or` `not`. Two ways to use them.

**On a bool property** — self-contained, both operands named:

```xml
<Border IsVisible="{e:lt {e:rw 100}, 600}" />   <!-- visible while the window is narrow -->
```

**Inside a `Match`** — the `Value` flows into operators without a left side, like a
subject in a switch expression:

```xml
<e:Match Value="{e:rw 100}">
  <e:Case When="{e:lt 600}" Content="mobile" />
  <e:Case When="{e:and {e:gte 600}, {e:lt 1024}}" Content="tablet" />
  <e:Else Content="laptop" />
</e:Match>
```

`Value` can be anything — a binding, a unit, a property result. The selection
re-evaluates live, on every resize and every operand change.

## Device states

The theme ships breakpoint conditions as resources (on `rmin` — the smaller window
side — and on width): `IsMobile`, `IsTablet`, `IsLaptop`, plus `IsMobileWidth` …,
`IsPortrait`, `IsLandscape` and combinations like `IsMobileLandscape`.

```xml
<StackPanel IsVisible="{e:dyn IsLaptop}" />
<e:Case When="{e:dyn IsMobile}" />
```

`dyn` resolves the resource against the target's own tree and re-evaluates live. On any
non-bool property it is simply `DynamicResource` under a short name — any value type
(brushes, sizes, …), live. Your own conditions work the same way — define them as
resources and reference them by key:

```xml
<ResourceDictionary xmlns:e="using:Extrava.XAML">
  <e:lt x:Key="IsCompact" Lhs="{e:rw 100}" Rhs="900" />
</ResourceDictionary>
```

## Style setters

Conditions work in styles too — including `FindAncestor` operands and `dyn` resources:

```xml
<Style Selector="Border.compact">
  <Setter Property="IsVisible" Value="{e:lt {e:rw 100}, 600}" />
  <Setter Property="Padding" Value="{e:rem 1, .5}" />
</Style>
```

A setter has no subject, so one-sided operators (`{e:lt 600}`) are unsatisfied there —
use the two-operand form.

## Project layout

```
XAML/                    the markup engine — one namespace for everything (Extrava.XAML)
├── Values/              value markups: Viewport (rw/rh/rmin/rmax/nw/nh/nmin/nmax),
│                        Font (rem, nem), Scaling (shared plumbing), ValueOps (min/max/clamp)
├── Conditions/          Condition (base + engine), Comparisons, Logic, Resolution
├── Controls/            the Match/Case/Else control and its theme
└── Resources.cs         dyn / sta
UI/                      the theme: ExtravaTheme, fonts, control themes, device states
samples/Extrava.Demo/    every feature in one window
tests/Extrava.Tests/     the headless suite
```

## Demo and tests

```bash
dotnet run --project samples/Extrava.Demo   # every feature in one window
dotnet run --project tests/Extrava.Tests    # the whole suite, headless
```

## Status

Young — expect the surface to move. Known limitations and every fix so far are listed
in [CHANGES.md](CHANGES.md); the big one: while several windows are open at once, a
shared resource condition follows the geometry of its first consumer's window until
that window closes, then hands over to the next.
