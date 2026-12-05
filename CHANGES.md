# Changes

Fixes and optimizations for Extrava on Avalonia 12.2.1 / .NET 10, verified by a new
headless test suite (`tests/Extrava.Tests`, 40 tests) and a demo app
(`samples/Extrava.Demo`).

`dyn` note: on a bool property it evaluates a condition resource live (see below);
on any other property it is `DynamicResource` under a short name — any value type,
resolved live (covered by a test that swaps a brush resource and sees the target
update).

## Anchor lifecycle (the shared-condition leak)

A shared resource condition (`{e:dyn IsMobile}` in `Conditions.axaml`) anchored to its
*first* consumer and never released it: if that page closed while the app kept running,
the page was retained and its bindings went stale until restart. The lifecycle is now
explicit:

- **Detach on tree death.** `Condition` watches its anchor; when the anchor leaves the
  logical tree, every operand binding is disposed and the unresolved operands are
  restored (a nested condition's change handler is unhooked too, so re-anchoring does
  not stack duplicates). Consumers see one final "unsatisfied" push.
- **Re-anchor on the next consumer.** Any consumer that arrives — `Match` on attach,
  `dyn`'s `LiveCondition`, a style-setter binding — anchors the condition to its own
  tree. Closing the first window hands the condition to the next live consumer, which
  then tracks *its* window's geometry.
- **Consumers release on detach.** `Match` drops its case resolutions when it leaves
  the tree (they were already rebuilt on every attach); `LiveCondition` unsubscribes
  when its element leaves and re-resolves when it comes back (virtualization,
  reparenting).
- Anchoring refuses a detached anchor once a detach has happened (`ILogical.
  IsAttachedToLogicalTree`), so a dying page cannot steal the anchor from a live one;
  before the first anchor an unattached control is fine (XAML creates elements
  before they enter the tree).

Covered by `LifecycleFacts` (two compiled-XAML trees sharing `IsMobile`: closing the
first window hands the condition to the second, which then tracks its own size).

Remaining edge, documented: while several windows are open at *once*, the condition
still follows the first tree — but it hands over as soon as that window closes.

## Value operators: min / max / clamp

CSS-style numeric value operators, as markup extensions (`XAML/Values/ValueOps.cs`):

```xml
<TextBlock FontSize="{e:clamp 12, {e:rw 3}, 40}" />   <!-- fluid typography -->
<Border Width="{e:min {e:rw 60}, 300}" />
<Border Width="{e:max {e:rw 30}, 200}" />
```

- `min(a, b[, c])` / `max(a, b[, c])` — smallest / largest operand; `clamp(min, val,
  max)` is `max(min, min(val, max))`, so `min` wins when `max < min` (CSS semantics).
- Operands are numbers, any unit markup, or nested value ops. All-constant operands
  fold at load time into a single number — no binding is built at all.
- Otherwise a `MultiBinding` runs the operands on the target control (so `FindAncestor`
  units like `{e:rw}` resolve there) and re-computes on every push. An operand that
  resolves to a non-number produces no value rather than a wrong one.
- Scalar numeric targets only (`Width`, `FontSize`, `Opacity` …); vector targets
  (`Thickness`, `CornerRadius`) are not supported here — `rem`/`nem` cover those.

Covered by `ValueOpsFacts` (compiled-XAML: clamp tracks the window within its limits,
min/max pick the right side, constants fold, fluid font size).

## README, package, CI

- **`README.md`** (new): getting started, the full unit/condition/value-op markup
  reference, device states, style setters, demo & test commands.
- **`Extrava.csproj`**: NuGet package metadata (version 0.1.0, description, tags, MIT
  expression, README packed into the package, generated XML docs, symbol package).
- **`.github/workflows/ci.yml`** (new): build + headless tests + `dotnet pack` on
  .NET 10, publishing the package as an artifact.
- **`LICENSE`** (new): MIT.

## Conditions in style setters and resources

A condition in a `<Setter>` could not use tree-based operands: the setter value is
instanced once per styled control, so the old code resolved the condition's operand
bindings detached — `{e:rw …}` operands fell back to `0` forever, and `{e:dyn Key}` in
a setter did not evaluate its condition at all. Now:

- `<Setter Property="IsVisible" Value="{e:lt {e:rw 100}, 600}"/>` returns a
  `MultiBinding` that receives the styled control itself (a pathless Self binding),
  anchors the condition to it when the style applies, and re-pushes on every change —
  FindAncestor operands resolve against the styled control's tree, on every target.
- `{e:dyn Key}` in a setter on a bool property goes through the same path: the
  resource condition is anchored to each styled control and evaluated live.
- Subject-less operators (`{e:lt 600}` with no left side) stay unsatisfied in setters
  (no subject in scope) — use the two-operand form there.

Why a `MultiBinding`: Avalonia 12's `Setter` instances `BindingBase` values per styled
control, but `BindingBase.CreateInstance` is internal, so a custom binding cannot be
written outside Avalonia — the MultiBinding instead receives the target control as
one of its values, which is what lets the condition anchor to it. Covered by
`SetterFacts` (compiled-XAML setter usage with resize tracking on every target,
dyn-in-setter, subject-less operators).

## Performance review round

Focus: the resize hot path (window drag → every `rw/rh/rmin` binding pushes → every
condition and Match re-evaluates, per frame) plus load-time costs.

- **`Presenter` incremental add/remove** (was O(n²)): every `Content` collection
  change did a full teardown and re-insert of all items — and XAML adds items one at
  a time, so loading n items cost n rebuilds of n items. Single adds/removes beside
  existing items are now applied in place; everything else (batches, first item,
  removing the last item, stale state) falls back to the full rebuild, which keeps
  the layout-slot handling correct. Covered by seven new `PresenterFacts`.
- **`Match.ResolveWhen` stacked resolutions** (leak): `OnAttachedToLogicalTree` fires
  on every re-attach (reparenting, virtualization), and each pass overwrote the
  case's resolution subscription without disposing the old one — change handlers
  accumulated, duplicating every later evaluation. The stale resolution is now
  disposed before re-resolving.
- **`Condition.RaiseChanged` event-args allocation**: allocated a
  `PropertyChangedEventArgs` on every operand push of every condition on every frame
  of a resize; the immutable "everything changed" sentinel is now a shared singleton.
- **`Match.SelectCase` LINQ**: `OfType<Else>().FirstOrDefault()` allocated enumerators
  on every re-evaluation while `Else` was the selected branch; replaced with a loop.
- **Shared resource conditions anchored to their first consumer and never released**
  (leak): fixed in the "Anchor lifecycle" round above.

## Operator semantics (subject vs. self-contained)

Both usage styles are supported and can be mixed in the same `Match`:

```xml
<!-- A: shared subject. Value flows into every operator without a left side. -->
<e:Match Value="{e:rw 100}">
    <e:Case When="{e:lt 600}" />                        <!-- subject < 600 -->
    <e:Case When="{e:and {e:lt 1024}, {e:gte 600}}" />  <!-- 600 <= subject < 1024 -->
    <e:Else />
</e:Match>

<!-- B: self-contained conditions, no Value needed; also works on bool properties. -->
<e:Case When="{e:lt {e:rw 100}, 600}" />
<Border IsVisible="{e:lt {e:rw 100}, 600}" />
```

- **Numeric text now compares numerically** (real bug found by the compiled-XAML tests):
  XAML attribute values arrive as *strings*, so `Value="75"` vs `When="{e:lt 600}"` was
  comparing `"75"` with `"600"` **ordinal** (`'7' > '6'` → always false). `Conditions.Compare`
  now compares anything that reads as a number numerically (invariant culture) — including
  two numeric texts — while non-numeric strings still compare ordinally.
- **A missing subject no longer compares as null**: `{e:lt 600}` with no `Lhs` and no
  subject in scope (a `Match` without a `Value`, or standalone on a bool property) used
  to evaluate `null < 600` → always true; it is now unsatisfied. Use `{e:lt lhs, rhs}` or
  `{e:isnull}` / `{e:issome}` for null checks.
- **`and`/`or` take three operands**: `{e:and {e:gte 30}, {e:lt 90}, {e:neq 42}}` (the
  XAML compiler matches constructors by argument count; chain nested `and`s for more).
- Documented the subject flow on `Match` and the comparison operators.

## Workspace

- **`Directory.Packages.props`** (new): central package management. The library csproj
  used `<PackageReference Include="Avalonia" />` with no version, which cannot restore
  without CPM. Avalonia is pinned to `12.2.1` (the repo was last built against 12.1.2).
- **`.gitignore`** (new) and `bin/` + `obj/` removed from git tracking (build output was
  committed).
- **`Extrava.slnx`** (new): solution with the library, the demo app and the test project.
- **`Extrava.csproj`**: excludes `samples/**` and `tests/**` from its inputs — the project
  sits at the repo root, so the SDK's default globbing was compiling the sibling projects'
  sources into the library.
- **`samples/Extrava.Demo`** (new): desktop demo showing `rem`/`nem`, `rw`/`rh`,
  `Match` breakpoints, `dyn` device states and the TextBox theme.
- **`tests/Extrava.Tests`** (new): headless runtime tests via `Avalonia.Headless` +
  a small console harness (`dotnet run --project tests/Extrava.Tests`).

## Repository structure

The source tree is reorganized by what the XAML author uses. All markups stay in the
single `Extrava.XAML` namespace regardless of folder, so nothing changes for consumers
(one xmlns covers everything):

```
XAML/
├── Values/        Viewport.cs (rw/rh/rmin/rmax/nw/nh/nmin/nmax), Font.cs (rem, nem),
│                  Scaling.cs (shared value plumbing), ValueOps.cs (min/max/clamp)
├── Conditions/    Condition.cs (base class + engine core), Comparisons.cs (eq…lte),
│                  Logic.cs (and/or/not/isnull/issome), Resolution.cs (anchoring:
│                  ConditionCarrier, SetterBinding, ConditionResolution)
├── Controls/      Match.axaml + Match.axaml.cs — the Match/Case/Else control and theme
└── Resources.cs   dyn / sta
```

- The old layout scattered the markups across `EMs/`, `Conds/` and loose root files, and
  `Operators.cs` was a grab-bag (engine + every operator + disposables in one file); each
  file now has exactly one role. `rem` and `nem` (RootEM/NearEM) are merged into
  `Font.cs` — they are the two font-scale units.
- `UI/Controles` renamed to `UI/Controls` (typo); `ExtravaTheme` paths updated.
- `UI/Test.axaml` was a demo page living inside the library (and only the demo used it);
  it moved to `samples/Extrava.Demo/Breakpoints.axaml` with a real name and namespace.
- The csproj's explicit `<AvaloniaResource Include="XAML\Conds\Match.axaml"/>` was
  redundant — the SDK's default globbing already embeds every `.axaml` — and is removed.

Verified behavior-neutral: full clean build (0 warnings) and the whole 40-test suite
pass unchanged.

## Bug fixes

### Conditions could never resolve tree-based operands (the big one)

`Condition.ProvideValue` resolved `{Binding}` operands immediately onto a **detached**
`Operand` object. Any binding with a `RelativeSource` (i.e. every `{e:rw}`, `{e:rh}`,
`{e:rmin}`, `{e:nw}` … operand) fell back to `FallbackValue = 0d` because a detached
object has no ancestors. Consequences: `When="{e:lt {e:rw 100}, 600}"` evaluated
`0 < 600` and was always true, and the whole `Conditions.axaml` device-state dictionary
(`IsMobile`, `IsTablet`, …) could never work.

Now `ProvideValue` returns the condition unresolved in object slots, and the consumer
anchors it to a live control (`Condition.Anchor`):

- `Match` anchors every case's `When` tree to itself when attached, running operand
  bindings in private anchor-scoped slots (`ConditionCarrier`) so `FindAncestor`
  resolves and pushes live updates.
- `{e:dyn Key}` on a **bool** property (`IsVisible="{e:dyn IsMobile}"`) returns a live
  binding (`LiveCondition`) that resolves the resource against the target control,
  anchors it, and re-evaluates on every operand change.
- `{e:dyn Key}` used **inside another condition** now returns the raw
  `DynamicResourceExtension`, which `Condition.Anchor` resolves against the anchor's
  resource scope. (In Avalonia 12 `DynamicResourceExtension` derives from `BindingBase`,
  so the old code was silently binding the extension itself and producing garbage.)

### `Match` condition tracking was dead code

`TrackConditionTree` only subscribed nodes that were `AvaloniaObject`, but every
condition class derives from `MarkupExtension` — so nothing was ever subscribed and a
case's condition changing never re-evaluated the selection. Rewritten around
`ConditionResolution`: the root condition's `INotifyPropertyChanged` is subscribed
(nested conditions forward their changes up), and per-case resolutions are disposed on
unsubscribe.

### Unresolved operands threw instead of being unsatisfied

An operand still holding a `Binding`/`DynamicResourceExtension` (no live anchor yet)
made `eq/neq/gt/gte/lt/lte` compare or even throw. They now report the case as
unsatisfied until the operand resolves. `Case.When="{e:dyn Key}"` (resource that is a
condition) is resolved through the same pipeline instead of never matching.

### `rem` bound to the DataContext when no theme existed yet

`Source = ExtravaTheme.Current` could be `null` at markup-resolution time (design time,
early startup), making the binding fall back to an inherited DataContext and silently
fail. `rem` now scales by `ExtravaTheme.DefaultREM` (16) in that case, and real bindings
carry a `FallbackValue`.

### `ExtravaTheme` never loaded the TextBox control theme

`TextBox.axaml` and `ThemeDark.axaml` existed but were not merged anywhere, so the
TextBox ControlTheme was dead code. Both are now merged into the theme's resources.

## Optimizations

- **Reflection cached**: `Condition` operand properties are cached per type
  (`ConcurrentDictionary<Type, PropertyInfo[]>`) instead of re-scanned on every
  `ProvideValue`/`Anchor`/`Track`.
- **O(n²) case cleanup**: the Reset/Move handling in `Match.OnCasesChanged` built a
  `HashSet` instead of calling `Cases.Contains` per subscription.
- **No reflection left in `Match`**: the old nested-node tracking walked every property
  of every node with reflection on each change; the new design subscribes one root
  handler per case.

## Internal API notes / known limitations

- `ExtravaTheme._REM` renamed to `REMProperty` (standard Avalonia naming); added
  `ExtravaTheme.DefaultREM` (16) and a XAML-friendly parameterless constructor.
- `Presenter` slot search still requires the `ContentPresenter` slot to be parented by a
  `Panel` (multi-child insertion needs a Panel). The slot index is now re-located before
  each replace, and a removed slot falls back to appending instead of throwing.
- A condition **resource** shared by several consumers anchors to the tree of its first
  consumer (`Condition.Anchor` is idempotent, first anchor wins). For responsive
  conditions this means the first window's geometry wins — across *simultaneously open*
  windows; closing that window hands the condition to the next consumer (see the
  "Anchor lifecycle" round).
