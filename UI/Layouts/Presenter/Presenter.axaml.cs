using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Metadata;

namespace Extrava.UI;

public partial class Presenter : Panel
{
    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<Presenter, IDataTemplate?>(nameof(ContentTemplate));

    public static readonly StyledProperty<Panel?> LayoutProperty =
        AvaloniaProperty.Register<Presenter, Panel?>(nameof(Layout));

    private readonly ObservableCollection<object> _content = new();
    private readonly List<(Panel Parent, Control Child)> _insertedItems = new();
    private readonly StackPanel _fallbackLayout = new();
    private Panel? _activeLayout;
    private ContentPresenter? _contentSlot;
    private Panel? _slotParent;
    private int _slotIndex;
    private bool _slotReplaced;

    [Content]
    public ObservableCollection<object> Content => _content;

    public IDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    public Panel? Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    public Presenter()
    {
        InitializeComponent();
        Content.CollectionChanged += OnContentChanged;
        SetLayout(Layout);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ContentTemplateProperty)
        {
            RefreshContent();
        }
        else if (change.Property == LayoutProperty)
            SetLayout(Layout);
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        RefreshContent();
    }

    private void OnContentChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Single adds/removes next to existing items are applied in place — a full rebuild
        // on every change would make loading n items one-by-one (as XAML does) O(n²).
        if (e.Action == NotifyCollectionChangedAction.Add && TryInsert(e))
            return;
        if (e.Action == NotifyCollectionChangedAction.Remove && TryRemove(e))
            return;

        RefreshContent();
    }

    /// <summary>Inserts one added item beside its neighbors without rebuilding the rest.</summary>
    private bool TryInsert(NotifyCollectionChangedEventArgs e)
    {
        // Batch adds, or the first item / an empty state — the slow path keeps the
        // layout-slot handling correct there.
        if (e.NewItems is not { Count: 1 } || _insertedItems.Count == 0)
            return false;

        var index = e.NewStartingIndex;
        if (index < 0 || index > _insertedItems.Count)
            return false;

        var parent = _insertedItems[0].Parent;
        var neighbor = _insertedItems[index == 0 ? 0 : index - 1].Child;
        var at = parent.Children.IndexOf(neighbor);
        if (at < 0)
            return false; // stale — rebuild

        var control = CreateControl(e.NewItems[0]!);
        parent.Children.Insert(index == 0 ? at : at + 1, control);
        _insertedItems.Insert(index, (parent, control));
        return true;
    }

    /// <summary>Removes one removed item without rebuilding the rest.</summary>
    private bool TryRemove(NotifyCollectionChangedEventArgs e)
    {
        // Removing the last item must restore the layout's slot — the slow path does that.
        if (e.OldItems is not { Count: 1 } || _insertedItems.Count <= 1)
            return false;

        var index = e.OldStartingIndex;
        if (index < 0 || index >= _insertedItems.Count)
            return false;

        var (parent, control) = _insertedItems[index];
        if (!parent.Children.Remove(control))
            return false; // stale — rebuild

        _insertedItems.RemoveAt(index);
        return true;
    }

    private void SetLayout(Panel? layout)
    {
        var effectiveLayout = layout ?? _fallbackLayout;

        if (ReferenceEquals(_activeLayout, effectiveLayout))
            return;

        ClearRenderedContent();

        if (_activeLayout is not null)
            Children.Remove(_activeLayout);

        _activeLayout = effectiveLayout;
        Children.Add(_activeLayout);
        var slot = FindContentSlot(_activeLayout);
        _slotParent = slot?.Parent;
        _contentSlot = slot?.Presenter;
        _slotIndex = _contentSlot is null ? -1 : _slotParent!.Children.IndexOf(_contentSlot);

        RefreshContent();
    }

    private void RefreshContent()
    {
        ClearRenderedContent();

        if (_activeLayout is null)
            return;

        if (_contentSlot is null && FindContentSlot(_activeLayout) is { } slot)
        {
            _slotParent = slot.Parent;
            _contentSlot = slot.Presenter;
            _slotIndex = _slotParent.Children.IndexOf(_contentSlot);
        }

        if (_contentSlot is not null && _slotParent is not null)
        {
            if (Content.Count == 0)
                return;

            // Re-locate the slot index in case the layout's children changed since the
            // slot was found; if the slot itself was removed, fall back to appending.
            _slotIndex = _slotParent.Children.IndexOf(_contentSlot);
            if (_slotIndex < 0)
            {
                _slotParent = null;
                _contentSlot = null;
            }
            else
            {
                _slotParent.Children.Remove(_contentSlot);
                _slotReplaced = true;
                InsertContent(_slotParent, _slotIndex);
                return;
            }
        }

        InsertContent(_activeLayout, _activeLayout.Children.Count);
    }

    private void InsertContent(Panel parent, int index)
    {
        foreach (var item in Content)
        {
            var control = CreateControl(item);
            parent.Children.Insert(index++, control);
            _insertedItems.Add((parent, control));
        }
    }

    private Control CreateControl(object item) => item as Control ?? new ContentPresenter
    {
        Content = item,
        ContentTemplate = ContentTemplate
    };

    private void ClearRenderedContent()
    {
        foreach (var (parent, child) in _insertedItems)
            parent.Children.Remove(child);

        _insertedItems.Clear();

        if (_slotReplaced && _slotParent is not null && _contentSlot is not null)
        {
            var insertAt = Math.Clamp(_slotIndex, 0, _slotParent.Children.Count);
            _slotParent.Children.Insert(insertAt, _contentSlot);
            _slotReplaced = false;
        }
    }

    private static (Panel Parent, ContentPresenter Presenter)? FindContentSlot(Panel panel)
    {
        foreach (var child in panel.Children)
        {
            if (child is ContentPresenter contentPresenter)
                return (panel, contentPresenter);

            if (child is Panel nestedPanel && FindContentSlot(nestedPanel) is { } nestedSlot)
                return nestedSlot;
        }

        return null;
    }
}