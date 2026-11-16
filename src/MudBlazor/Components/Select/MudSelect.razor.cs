// Copyright (c) MudBlazor 2021
// MudBlazor licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Services;
using MudBlazor.Utilities;
using MudBlazor.Utilities.Exceptions;

namespace MudBlazor
{
    public partial class MudSelect<T> : MudBaseInput<T>, IMudSelect, IMudShadowSelect
    {
        private HashSet<T> _selectedValues = new HashSet<T>();
        private IEqualityComparer<T> _comparer;
        private bool _dense;
        private string multiSelectionText;
        private bool? _selectAllChecked;
        private IKeyInterceptor _keyInterceptor;

        protected string OuterClassname =>
            new CssBuilder("mud-select")
            .AddClass(OuterClass)
            .Build();

        protected string Classname =>
            new CssBuilder("mud-select")
            .AddClass(Class)
            .Build();

        protected string InputClassname =>
            new CssBuilder("mud-select-input")
            .AddClass(InputClass)
            .Build();

        [Inject] private IKeyInterceptorFactory KeyInterceptorFactory { get; set; }
        [Inject] IScrollManager ScrollManager { get; set; }

        private string _elementId = "select_" + Guid.NewGuid().ToString().Substring(0, 8);

        private Task SelectNextItem() => SelectAdjacentItem(+1);

        private Task SelectPreviousItem() => SelectAdjacentItem(-1);

        private async Task SelectAdjacentItem(int direction)
        {
            if (_items == null || _items.Count == 0)
                return;
            var index = _items.FindIndex(x => x.ItemId == (string)_activeItemId);
            if (direction < 0 && index < 0)
                index = 0;
            MudSelectItem<T> item = null;
            // the loop allows us to jump over disabled items until we reach the next non-disabled one
            for (int i = 0; i < _items.Count; i++)
            {
                index += direction;
                if (index < 0)
                    index = 0;
                if (index >= _items.Count)
                    index = _items.Count - 1;
                if (IsSkippedByNavigation(_items[index]))
                    continue;
                item = _items[index];
                if (!MultiSelection && CommitOnKeyNavigation)
                {
                    _selectedValues.Clear();
                    _selectedValues.Add(item.Value);
                    await SetValueAsync(item.Value, updateText: true);
                    HilightItem(item);
                    break;
                }
                else
                {
                    // in multiselect mode (or with CommitOnKeyNavigation off) don't select anything, just hilight.
                    // selecting is done by Enter
                    HilightItem(item);
                    break;
                }
            }
            await _elementReference.SetText(Text);
            await ScrollToItemAsync(item);
        }
        private ValueTask ScrollToItemAsync(MudSelectItem<T> item)
            => item != null ? ScrollManager.ScrollToListItemAsync(item.ItemId) : ValueTask.CompletedTask;
        private async Task SelectFirstItem(string startChar = null)
        {
            if (_items == null || _items.Count == 0)
                return;
            var items = _items.Where(x => !IsSkippedByNavigation(x));
            var firstItem = items.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(startChar))
            {
                // find first item that starts with the letter
                var currentItem = items.FirstOrDefault(x => x.ItemId == (string)_activeItemId);
                if (currentItem != null &&
                    Converter.Set(currentItem.Value)?.ToLowerInvariant().StartsWith(startChar) == true)
                {
                    // this will step through all items that start with the same letter if pressed multiple times
                    items = items.SkipWhile(x => x != currentItem).Skip(1);
                }
                items = items.Where(x => Converter.Set(x.Value)?.ToLowerInvariant().StartsWith(startChar) == true);
            }
            var item = items.FirstOrDefault();
            if (item == null)
                return;
            if (!MultiSelection && CommitOnKeyNavigation)
            {
                _selectedValues.Clear();
                _selectedValues.Add(item.Value);
                await SetValueAsync(item.Value, updateText: true);
                HilightItem(item);
            }
            else
            {
                HilightItem(item);
            }
            await _elementReference.SetText(Text);
            await ScrollToItemAsync(item);
        }

        private async Task SelectLastItem()
        {
            if (_items == null || _items.Count == 0)
                return;
            var item = _items.LastOrDefault(x => !IsSkippedByNavigation(x));
            if (item == null)
                return;
            if (!MultiSelection && CommitOnKeyNavigation)
            {
                _selectedValues.Clear();
                _selectedValues.Add(item.Value);
                await SetValueAsync(item.Value, updateText: true);
                HilightItem(item);
            }
            else
            {
                HilightItem(item);
            }
            await _elementReference.SetText(Text);
            await ScrollToItemAsync(item);
        }

        /// <summary>
        /// The outer div's classnames, seperated by space.
        /// </summary>
        [Category(CategoryTypes.FormComponent.Appearance)]
        [Parameter] public string OuterClass { get; set; }

        /// <summary>
        /// Input's classnames, seperated by space.
        /// </summary>
        [Category(CategoryTypes.FormComponent.Appearance)]
        [Parameter] public string InputClass { get; set; }

        /// <summary>
        /// Fired when dropdown opens.
        /// </summary>
        [Category(CategoryTypes.FormComponent.Behavior)]
        [Parameter] public EventCallback OnOpen { get; set; }

        /// <summary>
        /// Fired when dropdown closes.
        /// </summary>
        [Category(CategoryTypes.FormComponent.Behavior)]
        [Parameter] public EventCallback OnClose { get; set; }

        /// <summary>
        /// Add the MudSelectItems here
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public RenderFragment ChildContent { get; set; }

        /// <summary>
        /// User class names for the popover, separated by space
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string PopoverClass { get; set; }

        /// <summary>
        /// If true (default), the dropdown popover width matches the select's anchor width.
        /// Set to false to let the popover size to its content — useful when the select lives
        /// in a narrow container (e.g. a table column filter cell) where an anchor-width dropdown
        /// would clip the item labels.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public bool RelativeWidth { get; set; } = true;

        /// <summary>
        /// User class names for the internal list, separated by space
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string ListClass { get; set; }

        /// <summary>
        /// If true, compact vertical padding will be applied to all Select items.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public bool Dense
        {
            get { return _dense; }
            set { _dense = value; }
        }

        /// <summary>
        /// The Open Select Icon
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Appearance)]
        public string OpenIcon { get; set; } = Icons.Material.Filled.ArrowDropDown;

        /// <summary>
        /// The Close Select Icon
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Appearance)]
        public string CloseIcon { get; set; } = Icons.Material.Filled.ArrowDropUp;

        /// <summary>
        /// If set to true and the MultiSelection option is set to true, a "select all" checkbox is added at the top of the list of items.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public bool SelectAll { get; set; }

        /// <summary>
        /// Define the text of the Select All option.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string SelectAllText { get; set; } = "Select all";

        /// <summary>
        /// Fires when SelectedValues changes.
        /// </summary>
        [Parameter] public EventCallback<IEnumerable<T>> SelectedValuesChanged { get; set; }

        /// <summary>
        /// Function to define a customized multiselection text.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public Func<List<string>, string> MultiSelectionTextFunc { get; set; }

        /// <summary>
        /// Parameter to define the delimited string separator.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public string Delimiter { get; set; } = ", ";

        /// <summary>
        /// Set of selected values. If MultiSelection is false it will only ever contain a single value. This property is two-way bindable.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Data)]
        public IEnumerable<T> SelectedValues
        {
            get
            {
                if (_selectedValues == null)
                    _selectedValues = new HashSet<T>(_comparer);
                return _selectedValues;
            }
            set
            {
                var set = value ?? new HashSet<T>(_comparer);
                if (SelectedValues.Count() == set.Count() && _selectedValues.All(x => set.Contains(x)))
                    return;
                _selectedValues = new HashSet<T>(set, _comparer);
                SelectionChangedFromOutside?.Invoke(_selectedValues);
                if (!MultiSelection)
                    SetValueAsync(_selectedValues.FirstOrDefault()).AndForget();
                else
                {
                    //Warning. Here the Converter was not set yet
                    if (MultiSelectionTextFunc != null)
                    {
                        SetCustomizedTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))),
                            selectedConvertedValues: SelectedValues.Select(x => Converter.Set(x)).ToList(),
                            multiSelectionTextFunc: MultiSelectionTextFunc).AndForget();
                    }
                    else
                    {
                        SetTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))), updateValue: false).AndForget();
                    }
                }
                SelectedValuesChanged.InvokeAsync(new HashSet<T>(SelectedValues, _comparer));
                if (MultiSelection && typeof(T) == typeof(string))
                    SetValueAsync((T)(object)Text, updateText: false).AndForget();
            }
        }

        /// <summary>
        /// The Comparer to use for comparing selected values internally.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public IEqualityComparer<T> Comparer
        {
            get => _comparer;
            set
            {
                _comparer = value;
                // Apply comparer and refresh selected values
                _selectedValues = new HashSet<T>(_selectedValues, _comparer);
                SelectedValues = _selectedValues;
            }
        }

        private Func<T, string> _toStringFunc = x => x?.ToString();

        private MudInput<string> _elementReference;

        /// <summary>
        /// Defines how values are displayed in the drop-down list
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public Func<T, string> ToStringFunc
        {
            get => _toStringFunc;
            set
            {
                if (_toStringFunc == value)
                    return;
                _toStringFunc = value;
                Converter = new Converter<T>
                {
                    SetFunc = _toStringFunc ?? (x => x?.ToString()),
                    //GetFunc = LookupValue,
                };
            }
        }

        public MudSelect()
        {
            Adornment = Adornment.End;
            IconSize = Size.Medium;
        }

        protected override void OnAfterRender(bool firstRender)
        {
            base.OnAfterRender(firstRender);
            if (firstRender && Value != null)
            {
                // we need to render the initial Value which is not possible without the items
                // which supply the RenderFragment. So in this case, a second render is necessary
                StateHasChanged();
            }
            UpdateSelectAllChecked();
            lock (this)
            {
                if (_renderComplete != null)
                {
                    _renderComplete.TrySetResult();
                    _renderComplete = null;
                }
            }
        }


        private Task WaitForRender()
        {
            Task t = null;
            lock (this)
            {
                if (_renderComplete != null)
                    return _renderComplete.Task;
                _renderComplete = new TaskCompletionSource();
                t = _renderComplete.Task;
            }
            StateHasChanged();
            return t;
        }

        private TaskCompletionSource _renderComplete;

        /// <summary>
        /// Returns whether or not the Value can be found in items. If not, the Select will display it as a string.
        /// </summary>
        protected bool CanRenderValue
        {
            get
            {
                if (Value == null)
                    return false;
                if (!_shadowLookup.TryGetValue(Value, out var item))
                    return false;
                return (item.ChildContent != null || item.SelectedText != null);
            }
        }

        protected bool IsValueInList
        {
            get
            {
                if (Value == null)
                    return false;
                return _shadowLookup.TryGetValue(Value, out var _);
            }
        }

        protected RenderFragment GetSelectedValuePresenter()
        {
            if (Value == null)
                return null;
            if (!_shadowLookup.TryGetValue(Value, out var item))
                return null; //<-- for now. we'll add a custom template to present values (set from outside) which are not on the list?
            // An explicit SelectedText overrides the item's ChildContent in the closed input —
            // lets a dropdown option carry a longer label than fits the collapsed select.
            if (item.SelectedText != null)
                return builder => builder.AddContent(0, item.SelectedText);
            return item.ChildContent;
        }

        protected override Task UpdateValuePropertyAsync(bool updateText)
        {
            // For MultiSelection of non-string T's we don't update the Value!!!
            if (typeof(T) == typeof(string) || !MultiSelection)
                base.UpdateValuePropertyAsync(updateText);
            return Task.CompletedTask;
        }

        protected override Task UpdateTextPropertyAsync(bool updateValue)
        {
            // when multiselection is true, we return
            // a comma separated list of selected values
            if (MultiSelectionTextFunc != null)
            {
                return MultiSelection
                    ? SetCustomizedTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))),
                        selectedConvertedValues: SelectedValues.Select(x => Converter.Set(x)).ToList(),
                        multiSelectionTextFunc: MultiSelectionTextFunc)
                    : base.UpdateTextPropertyAsync(updateValue);
            }
            else
            {
                return MultiSelection
                    ? SetTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))))
                    : base.UpdateTextPropertyAsync(updateValue);
            }
        }

        internal event Action<ICollection<T>> SelectionChangedFromOutside;

        private bool _multiSelection;
        /// <summary>
        /// If true, multiple values can be selected via checkboxes which are automatically shown in the dropdown
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public bool MultiSelection
        {
            get => _multiSelection;
            set
            {
                if (value != _multiSelection)
                {
                    _multiSelection = value;
                    UpdateTextPropertyAsync(false).AndForget();
                }
            }
        }

        /// <summary>
        /// The collection of items within this select
        /// </summary>
        public IReadOnlyList<MudSelectItem<T>> Items => _items;

        protected internal List<MudSelectItem<T>> _items = new();
        protected Dictionary<T, MudSelectItem<T>> _valueLookup = new();
        protected Dictionary<T, MudSelectItem<T>> _shadowLookup = new();

        // note: this must be object to satisfy MudList
        private object _activeItemId = null;

        internal bool Add(MudSelectItem<T> item)
        {
            if (item == null)
                return false;
            bool? result = null;
            if (!_items.Select(x => x.Value).Contains(item.Value))
            {
                _items.Add(item);

                if (item.Value != null)
                {
                    _valueLookup[item.Value] = item;
                    if (item.Value.Equals(Value) && !MultiSelection)
                        result = true;
                }
            }
            UpdateSelectAllChecked();
            if (result.HasValue == false)
            {
                result = item.Value?.Equals(Value);
            }
            return result == true;
        }

        internal void Remove(MudSelectItem<T> item)
        {
            _items.Remove(item);
            if (item.Value != null)
                _valueLookup.Remove(item.Value);
        }

        /// <summary>
        /// Sets the maxheight the Select can have when open.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public int MaxHeight { get; set; } = 300;

        /// <summary>
        /// Set the anchor origin point to determen where the popover will open from.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public Origin AnchorOrigin { get; set; } = Origin.TopCenter;

        /// <summary>
        /// Sets the transform origin point for the popover.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public Origin TransformOrigin { get; set; } = Origin.TopCenter;

        /// <summary>
        /// Sets the direction the Select menu should open.
        /// </summary>
        [ExcludeFromCodeCoverage]
        [Obsolete("Use AnchorOrigin or TransformOrigin instead.", true)]
        [Parameter] public Direction Direction { get; set; } = Direction.Bottom;

        /// <summary>
        /// If true, the Select menu will open either before or after the input (left/right).
        /// </summary>
        [ExcludeFromCodeCoverage]
        [Obsolete("Use AnchorOrigin or TransformOrigin instead.", true)]
        [Parameter] public bool OffsetX { get; set; }

        /// <summary>
        /// If true, the Select menu will open either before or after the input (top/bottom).
        /// </summary>
        /// [ExcludeFromCodeCoverage]
        [Obsolete("Use AnchorOrigin or TransformOrigin instead.", true)]
        [Parameter] public bool OffsetY { get; set; }

        /// <summary>
        /// If true, the Select's input will not show any values that are not defined in the dropdown.
        /// This can be useful if Value is bound to a variable which is initialized to a value which is not in the list
        /// and you want the Select to show the label / placeholder instead.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public bool Strict { get; set; }

        /// <summary>
        /// Show clear button.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public bool Clearable { get; set; } = false;

        /// <summary>
        /// If true, prevent scrolling while dropdown is open.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public bool LockScroll { get; set; } = false;

        /// <summary>
        /// Button click event for clear button. Called after text and value has been cleared.
        /// </summary>
        [Parameter] public EventCallback<MouseEventArgs> OnClearButtonClick { get; set; }

        internal bool _isOpen;

        public string _currentIcon { get; set; }

        public async Task SelectOption(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                if (!MultiSelection)
                    await CloseMenu();
                return;
            }
            await SelectOption(_items[index].Value);
        }

        public async Task SelectOption(object obj)
        {
            var value = (T)obj;
            if (MultiSelection)
            {
                // multi-selection: menu stays open
                if (!_selectedValues.Contains(value))
                    _selectedValues.Add(value);
                else
                    _selectedValues.Remove(value);

                if (MultiSelectionTextFunc != null)
                {
                    await SetCustomizedTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))),
                        selectedConvertedValues: SelectedValues.Select(x => Converter.Set(x)).ToList(),
                        multiSelectionTextFunc: MultiSelectionTextFunc);
                }
                else
                {
                    await SetTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))), updateValue: false);
                }

                UpdateSelectAllChecked();
                await BeginValidateAsync();
            }
            else
            {
                // single selection
                // CloseMenu(true) doesn't close popover in BSS
                await CloseMenu(false);

                if (EqualityComparer<T>.Default.Equals(Value, value))
                {
                    StateHasChanged();
                    return;
                }

                await SetValueAsync(value);
                _elementReference.SetText(Text).AndForget();
                _selectedValues.Clear();
                _selectedValues.Add(value);
            }

            await HilightItemForValueAsync(value);
            await SelectedValuesChanged.InvokeAsync(SelectedValues);
            if (MultiSelection && typeof(T) == typeof(string))
                await SetValueAsync((T)(object)Text, updateText: false);
            await InvokeAsync(StateHasChanged);
        }

        private async Task HilightItemForValueAsync(T value)
        {
            if (value == null)
            {
                HilightItem(null);
                return;
            }
            await WaitForRender();
            _valueLookup.TryGetValue(value, out var item);
            HilightItem(item);
        }

        private async void HilightItem(MudSelectItem<T> item)
        {
            _activeItemId = item?.ItemId;
            // we need to make sure we are just after a render here or else there will be race conditions
            await WaitForRender();
            // Note: this is a hack but I found no other way to make the list hilight the currently hilighted item
            // without the delay it always shows the previously hilighted item because the popup items don't exist yet
            // they are only registered after they are rendered, so we need to render again!
            await Task.Delay(1);
            StateHasChanged();
        }

        private async Task HilightSelectedValue()
        {
            await WaitForRender();
            if (MultiSelection)
                HilightItem(_items.FirstOrDefault(x => !IsSkippedByNavigation(x)));
            else
                await HilightItemForValueAsync(Value);
        }

        private void UpdateSelectAllChecked()
        {
            if (MultiSelection && SelectAll)
            {
                // LazyPopover: the real items live inside the popover, so before the first open _items is
                // empty while _selectedValues may be full. Falling through would set the tri-state to
                // "indeterminate" for a fully-selected select and flash that icon on the first open. Leave
                // the previous value alone until the items register — Add() calls this again as they do.
                if (_items.Count == 0 && _selectedValues.Count > 0)
                    return;

                // Fork (SearchBox): while a search is active the tri-state describes the MATCHING items only,
                // because that is what a click on it selects or clears.
                if (SearchActive)
                {
                    var visible = _items.Where(x => !x.Disabled && x.Value != null && !IsItemFilteredOut(x)).ToList();
                    var selectedVisible = visible.Count(x => _selectedValues.Contains(x.Value));
                    _selectAllChecked = selectedVisible == 0 ? false : selectedVisible == visible.Count ? true : null;
                    return;
                }

                var oldState = _selectAllChecked;
                if (_selectedValues.Count == 0)
                {
                    _selectAllChecked = false;
                }
                else if (_items.Count == _selectedValues.Count)
                {
                    _selectAllChecked = true;
                }
                else
                {
                    _selectAllChecked = null;
                }
            }
        }

        public async Task ToggleMenu()
        {
            if (GetDisabledState() || GetReadOnlyState())
                return;
            if (_isOpen)
                await CloseMenu(true);
            else
                await OpenMenu();
        }

        /// <summary>
        /// When true, the dropdown popover is not rendered until the select is first opened.
        /// A mounted popover connects 2 ResizeObservers + a MutationObserver (mudPopover.js) even while
        /// closed, so a data-dense page full of never-opened selects (a column-filter row, an inline
        /// row editor) pays that herd for nothing. Defaults to false — the upstream eager behaviour — so
        /// the first open keeps its animation and pays no extra mount. ZenUI switches it on for
        /// table-context instances only (ZenStyle Table or DataGrid). Note the Zen wrapper controls
        /// (ZenEnumSelect, ZenAutocomplete, ...) do not forward this parameter, so it cannot be set
        /// from such a call site - drive it through ZenStyle, or set it directly on a Zen*Base / Mud*.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public bool LazyPopover { get; set; }

        /// <summary>
        /// Upstream behaviour (default true): in a single-select, every keyboard navigation step of the OPEN
        /// dropdown — a typed letter (type-ahead), ArrowUp / ArrowDown, Home, End — immediately selects the item
        /// it lands on and raises ValueChanged. That is harmless for a form field saved by a button, but a field
        /// that persists on every value change (and fires side effects such as SAP pushes or e-mails) commits an
        /// unintended value on the way to the intended one: typing "S" assigned the first S-user.
        /// When false the keys only highlight the item (and scroll to it); Enter or a click commits it, which is
        /// what multi-select already does. Ignored when MultiSelection is on.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.Behavior)]
        public bool CommitOnKeyNavigation { get; set; } = true;

        #region Fork: search box in the dropdown

        /// <summary>
        /// Fork: shows a search box at the top of the open dropdown; typing hides the items whose text does not
        /// contain it (case- and accent-insensitive). The box takes the focus when the dropdown opens. While a
        /// search is active, Select all (multi-select) selects / clears only the matching items. Default false.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public bool SearchBox { get; set; }

        /// <summary>
        /// Fork: the search box is shown only when the select has at least this many items (a three-item list
        /// needs no search). Counted from the always-registered shadow items, so it is known before the first open.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListBehavior)]
        public int SearchBoxMinItems { get; set; }

        /// <summary>Fork: placeholder (and aria-label) of the search box.</summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string SearchBoxPlaceholder { get; set; } = "Search";

        /// <summary>Fork: text shown in the list when no item matches the search.</summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string SearchNoMatchText { get; set; } = "No match";

        /// <summary>Fork: the Select all caption while a search is active (null = SelectAllText).</summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string SearchSelectAllText { get; set; }

        private string _searchText = string.Empty;
        // Bumped to re-create the <input> (via @key) when the text is reset: the input has no server-rendered value.
        private int _searchGeneration;
        private ElementReference _searchInput;

        protected bool SearchBoxVisible => SearchBox && _shadowLookup.Count >= SearchBoxMinItems;

        protected bool SearchActive => SearchBoxVisible && !string.IsNullOrWhiteSpace(_searchText);

        /// <summary>
        /// Fork: true when the item is hidden by the current search text. Matches the item's display text
        /// (the Converter / ToStringFunc text) as a substring, ignoring case and accents ("hatarido" finds "Határidő").
        /// </summary>
        internal bool IsItemFilteredOut(MudSelectItem<T> item)
        {
            if (!SearchActive || item == null)
                return false;
            var text = Converter.Set(item.Value) ?? string.Empty;
            return CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, _searchText.Trim(),
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0;
        }

        // Keyboard navigation jumps over disabled AND filtered-out items.
        private bool IsSkippedByNavigation(MudSelectItem<T> item) => item.Disabled || IsItemFilteredOut(item);

        private async Task OnSearchInputAsync(ChangeEventArgs e)
        {
            await ApplySearchTextAsync(e.Value?.ToString() ?? string.Empty);
        }

        private async Task ApplySearchTextAsync(string text)
        {
            if (_searchText == text)
                return;
            _searchText = text;
            foreach (var item in _items.ToList())
                item.Redraw();
            UpdateSelectAllChecked();
            // Keep the highlight on a visible item, so Enter / the arrows start from the first match.
            var active = _items.FirstOrDefault(x => x.ItemId == (string)_activeItemId);
            if (active == null || IsSkippedByNavigation(active))
            {
                var first = _items.FirstOrDefault(x => !IsSkippedByNavigation(x));
                HilightItem(first);
                await ScrollToItemAsync(first);
            }
            StateHasChanged();
        }

        // Called before the dropdown renders on open: every opening starts with an empty search.
        private void ResetSearch()
        {
            if (string.IsNullOrEmpty(_searchText))
                return;
            _searchText = string.Empty;
            // The old <input> is about to be removed; FocusSearchAsync must wait for the new one.
            _staleSearchInputId = _searchInput.Id;
            _searchGeneration++;
            foreach (var item in _items.ToList())
                item.Redraw();
            UpdateSelectAllChecked();
        }

        private string _staleSearchInputId;
        private bool _searchFocusedOnce;

        // The dropdown content is rendered by the MudPopoverProvider, not in this component's render, so right after
        // an open the box may not exist yet (first open of a lazy popover: the reference is unset; after a reset: it
        // still points at the old, removed element). Retry briefly until the current box takes the focus.
        private async Task FocusSearchAsync()
        {
            for (var attempt = 0; attempt < 20; attempt++)
            {
                if (!SearchBoxVisible || !_isOpen)
                    return;
                if (_searchInput.Context != null && _searchInput.Id != _staleSearchInputId)
                {
                    try
                    {
                        await _searchInput.FocusAsync();
                        // A popover created already open (the first open of a lazy one) is visibility:hidden
                        // until it has been placed (mud-popover-pending-placement), and the browser ignores
                        // focus() on a hidden element without an error. Focus once more after the placement.
                        if (!_searchFocusedOnce)
                        {
                            _searchFocusedOnce = true;
                            foreach (var delay in new[] { 80, 200 })
                            {
                                await Task.Delay(delay);
                                if (!SearchBoxVisible || !_isOpen)
                                    return;
                                await _searchInput.FocusAsync();
                            }
                        }
                        return;
                    }
                    catch (Exception)
                    {
                        // Not in the DOM yet, or the circuit is going away: try again shortly / give up below.
                    }
                }
                await Task.Delay(30);
            }
        }

        private async Task OnSearchKeyDownAsync(KeyboardEventArgs e)
        {
            switch (e.Key)
            {
                case "ArrowDown":
                    await SelectNextItem();
                    break;
                case "ArrowUp":
                    await SelectPreviousItem();
                    break;
                case "Enter":
                case "NumpadEnter":
                    var index = _items.FindIndex(x => x.ItemId == (string)_activeItemId);
                    if (index >= 0 && !IsSkippedByNavigation(_items[index]))
                    {
                        await SelectOption(index);
                        if (MultiSelection)
                        {
                            // SelectOption does not tell the items (only a mouse click flips the item's own
                            // checkbox), so the ticked state of the toggled item would stay stale.
                            SelectionChangedFromOutside?.Invoke(_selectedValues);
                            await _elementReference.SetText(Text);
                        }
                    }
                    break;
                case "Escape":
                    await CloseMenu(true);
                    break;
                case "Tab":
                    await CloseMenu(false);
                    break;
            }
        }

        // A click on an item (a non-focusable element) takes the focus away from the box; give it back while the
        // dropdown is open, so typing keeps filtering. A click outside closes the menu first (overlay mousedown),
        // so this does not trap the focus.
        private Task OnSearchFocusOutAsync(FocusEventArgs e) => FocusSearchAsync();

        #endregion

        // Lazy dropdown popover: gates the <MudPopover> in the markup so a CLOSED select doesn't connect its
        // ResizeObservers + MutationObserver (mudPopover.js). The shadow items (the hidden ChildContent copy)
        // still resolve the selected-value display when closed, so nothing visible changes. On a data-dense
        // page (e.g. a column-filter row with a select per column) this keeps every closed select out of the
        // observer herd. Once opened it stays mounted, so re-opening behaves exactly as before.
        private bool _hasEverOpened;

        public async Task OpenMenu()
        {
            if (GetDisabledState() || GetReadOnlyState())
                return;
            _isOpen = true;
            _hasEverOpened = true;
            ResetSearch();
            UpdateIcon();
            StateHasChanged();
            await HilightSelectedValue();
            // Fork (SearchBox): move the focus into the search box once the popover provider has rendered it
            // (not awaited: it may retry for a moment, and the rest of the opening must not wait for it).
            FocusSearchAsync().AndForget();
            //Scroll the active item on each opening
            if (_activeItemId != null)
            {
                var index = _items.FindIndex(x => x.ItemId == (string)_activeItemId);
                if (index > 0)
                {
                    var item = _items[index];
                    await ScrollToItemAsync(item);
                }
            }
            //disable escape propagation: if selectmenu is open, only the select popover should close and underlying components should not handle escape key
            await _keyInterceptor.UpdateKey(new() { Key = "Escape", StopDown = "Key+none" });

            await OnOpen.InvokeAsync();
        }

        public async Task CloseMenu(bool focusAgain = true)
        {
            _isOpen = false;
            UpdateIcon();
            if (focusAgain == true)
            {
                StateHasChanged();
                await OnBlur.InvokeAsync(new FocusEventArgs());
                _elementReference.FocusAsync().AndForget(ignoreExceptions: true);
                StateHasChanged();
            }

            //enable escape propagation: the select popover was closed, now underlying components are allowed to handle escape key
            await _keyInterceptor.UpdateKey(new() { Key = "Escape", StopDown = "none" });

            await OnClose.InvokeAsync();
        }

        private void UpdateIcon()
        {
            _currentIcon = !string.IsNullOrWhiteSpace(AdornmentIcon) ? AdornmentIcon : _isOpen ? CloseIcon : OpenIcon;
        }

        protected override void OnInitialized()
        {
            base.OnInitialized();
            UpdateIcon();
        }

        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            UpdateIcon();
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                _keyInterceptor = KeyInterceptorFactory.Create();

                await _keyInterceptor.Connect(_elementId, new KeyInterceptorOptions()
                {
                    //EnableLogging = true,
                    TargetClass = "mud-input-control",
                    Keys = {
                        new KeyOptions { Key=" ", PreventDown = "key+none" }, //prevent scrolling page, toggle open/close
                        new KeyOptions { Key="ArrowUp", PreventDown = "key+none" }, // prevent scrolling page, instead hilight previous item
                        new KeyOptions { Key="ArrowDown", PreventDown = "key+none" }, // prevent scrolling page, instead hilight next item
                        new KeyOptions { Key="Home", PreventDown = "key+none" },
                        new KeyOptions { Key="End", PreventDown = "key+none" },
                        new KeyOptions { Key="Escape" },
                        new KeyOptions { Key="Enter", PreventDown = "key+none" },
                        new KeyOptions { Key="NumpadEnter", PreventDown = "key+none" },
                        new KeyOptions { Key="a", PreventDown = "key+ctrl" }, // select all items instead of all page text
                        new KeyOptions { Key="A", PreventDown = "key+ctrl" }, // select all items instead of all page text
                        new KeyOptions { Key="/./", SubscribeDown = true, SubscribeUp = true }, // for our users
                    },
                });
                _keyInterceptor.KeyDown += HandleKeyDown;
                _keyInterceptor.KeyUp += HandleKeyUp;
            }

            await base.OnAfterRenderAsync(firstRender);
        }

        public void CheckGenericTypeMatch(object select_item)
        {
            var itemT = select_item.GetType().GenericTypeArguments[0];
            if (itemT != typeof(T))
                throw new GenericTypeMismatchException("MudSelect", "MudSelectItem", typeof(T), itemT);
        }

        public override ValueTask FocusAsync()
        {
            return _elementReference.FocusAsync();
        }

        public override ValueTask BlurAsync()
        {
            return _elementReference.BlurAsync();
        }

        public override ValueTask SelectAsync()
        {
            return _elementReference.SelectAsync();
        }

        public override ValueTask SelectRangeAsync(int pos1, int pos2)
        {
            return _elementReference.SelectRangeAsync(pos1, pos2);
        }

        /// <summary>
        /// Extra handler for clearing selection.
        /// </summary>
        protected async ValueTask SelectClearButtonClickHandlerAsync(MouseEventArgs e)
        {
            await SetValueAsync(default, false);
            await SetTextAsync(default, false);
            _selectedValues.Clear();
            await BeginValidateAsync();
            StateHasChanged();
            await SelectedValuesChanged.InvokeAsync(_selectedValues);
            await OnClearButtonClick.InvokeAsync(e);
        }

        protected async Task SetCustomizedTextAsync(string text, bool updateValue = true,
            List<string> selectedConvertedValues = null,
            Func<List<string>, string> multiSelectionTextFunc = null)
        {
            // The Text property of the control is updated
            Text = multiSelectionTextFunc?.Invoke(selectedConvertedValues);

            // The comparison is made on the multiSelectionText variable
            if (multiSelectionText != text)
            {
                multiSelectionText = text;
                if (!string.IsNullOrWhiteSpace(multiSelectionText))
                    Touched = true;
                if (updateValue)
                    await UpdateValuePropertyAsync(false);
                await TextChanged.InvokeAsync(multiSelectionText);
            }
        }

        /// <summary>
        /// Custom checked icon.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string CheckedIcon { get; set; } = Icons.Material.Filled.CheckBox;

        /// <summary>
        /// Custom unchecked icon.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string UncheckedIcon { get; set; } = Icons.Material.Filled.CheckBoxOutlineBlank;

        /// <summary>
        /// Custom indeterminate icon.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.FormComponent.ListAppearance)]
        public string IndeterminateIcon { get; set; } = Icons.Material.Filled.IndeterminateCheckBox;

        /// <summary>
        /// The checkbox icon reflects the select all option's state
        /// </summary>
        protected string SelectAllCheckBoxIcon
        {
            get
            {
                return _selectAllChecked.HasValue ? _selectAllChecked.Value ? CheckedIcon : UncheckedIcon : IndeterminateIcon;
            }
        }

        internal async void HandleKeyDown(KeyboardEventArgs obj)
        {
            if (GetDisabledState() || GetReadOnlyState())
                return;
            var key = obj.Key.ToLowerInvariant();
            if (_isOpen && key.Length == 1 && key != " " && !(obj.CtrlKey || obj.ShiftKey || obj.AltKey || obj.MetaKey))
            {
                await SelectFirstItem(key);
                return;
            }
            switch (obj.Key)
            {
                case "Tab":
                    await CloseMenu(false);
                    break;
                case "ArrowUp":
                    if (obj.AltKey == true)
                    {
                        await CloseMenu();
                        break;
                    }
                    else if (_isOpen == false)
                    {
                        await OpenMenu();
                        break;
                    }
                    else
                    {
                        await SelectPreviousItem();
                        break;
                    }
                case "ArrowDown":
                    if (obj.AltKey == true)
                    {
                        await OpenMenu();
                        break;
                    }
                    else if (_isOpen == false)
                    {
                        await OpenMenu();
                        break;
                    }
                    else
                    {
                        await SelectNextItem();
                        break;
                    }
                case " ":
                    await ToggleMenu();
                    break;
                case "Escape":
                    await CloseMenu(true);
                    break;
                case "Home":
                    // LazyPopover: the real MudSelectItems live inside the popover, so on a never-opened lazy
                    // select _items is empty and SelectFirstItem/SelectLastItem silently no-op (they
                    // early-return on Count == 0). Open first — OpenMenu awaits HilightSelectedValue, which
                    // begins with WaitForRender(), so the items are registered by the time we select.
                    // Keyed on LazyPopover, NOT on _items.Count, so the condition is statically false in eager
                    // mode: an eager select with a legitimately empty list (e.g. the FK-junction dialogs whose
                    // "ID NOT IN (...)" where-clause can exclude every remaining option) must not pop open an
                    // empty dropdown and its full-screen overlay. In lazy mode the list is left open, matching
                    // how ArrowUp/ArrowDown already behave on a closed select.
                    if (LazyPopover && !_hasEverOpened && !_isOpen)
                        await OpenMenu();
                    await SelectFirstItem();
                    break;
                case "End":
                    if (LazyPopover && !_hasEverOpened && !_isOpen)
                        await OpenMenu();
                    await SelectLastItem();
                    break;
                case "Enter":
                case "NumpadEnter":
                    var index = _items.FindIndex(x => x.ItemId == (string)_activeItemId);
                    if (!MultiSelection)
                    {
                        if (!_isOpen)
                        {
                            await OpenMenu();
                            return;
                        }
                        // this also closes the menu
                        await SelectOption(index);
                        break;
                    }
                    else
                    {
                        if (_isOpen == false)
                        {
                            await OpenMenu();
                            break;
                        }
                        else
                        {
                            await SelectOption(index);
                            await _elementReference.SetText(Text);
                            break;
                        }
                    }
                case "a":
                case "A":
                    if (obj.CtrlKey == true)
                    {
                        if (MultiSelection)
                        {
                            // Same lazy trap as Home/End, but this one loses data: on a never-opened lazy
                            // multi-select _selectAllChecked is still null, so SelectAllClickAsync flips it to
                            // true and SelectAllItems() rebuilds _selectedValues from an EMPTY _items —
                            // silently wiping the user's selection instead of selecting everything. The column
                            // filter cells render SelectAll="true" and stay lazy, so open first.
                            if (LazyPopover && !_hasEverOpened && !_isOpen)
                                await OpenMenu();
                            await SelectAllClickAsync();
                            //If we didn't add delay, it won't work.
                            await WaitForRender();
                            await Task.Delay(1);
                            StateHasChanged();
                            //It only works when selecting all, not render unselect all.
                            //UpdateSelectAllChecked();
                        }
                    }
                    break;
            }
            OnKeyDown.InvokeAsync(obj).AndForget();

        }

        internal void HandleKeyUp(KeyboardEventArgs obj)
        {
            OnKeyUp.InvokeAsync(obj).AndForget();
        }

        [ExcludeFromCodeCoverage]
        [Obsolete("Use Clear instead.", true)]
        public Task ClearAsync() => Clear();

        /// <summary>
        /// Clear the selection
        /// </summary>
        public async Task Clear()
        {
            await SetValueAsync(default, false);
            await SetTextAsync(default, false);
            _selectedValues.Clear();
            await BeginValidateAsync();
            StateHasChanged();
            await SelectedValuesChanged.InvokeAsync(_selectedValues);
        }

        private async Task SelectAllClickAsync()
        {
            // Manage the fake tri-state of a checkbox
            if (!_selectAllChecked.HasValue)
                _selectAllChecked = true;
            else if (_selectAllChecked.Value)
                _selectAllChecked = false;
            else
                _selectAllChecked = true;
            // Define the items selection
            if (_selectAllChecked.Value == true)
                await SelectAllItems();
            else if (SearchActive)
                await ClearMatchingItemsAsync();
            else
                await Clear();
        }

        // Fork (SearchBox): replace the multi-selection with the given set and publish it like SelectAllItems does.
        // The items' checkboxes are told explicitly (SelectionChangedFromOutside): the parent's echo of the same set
        // returns early in the SelectedValues setter and would not update them.
        private async Task ApplyMultiSelectionAsync(HashSet<T> selectedValues)
        {
            _selectedValues = new HashSet<T>(selectedValues, _comparer);
            if (MultiSelectionTextFunc != null)
            {
                await SetCustomizedTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))),
                    selectedConvertedValues: SelectedValues.Select(x => Converter.Set(x)).ToList(),
                    multiSelectionTextFunc: MultiSelectionTextFunc);
            }
            else
            {
                await SetTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))), updateValue: false);
            }
            _selectedValues = new HashSet<T>(selectedValues, _comparer);
            SelectionChangedFromOutside?.Invoke(_selectedValues);
            UpdateSelectAllChecked();
            await BeginValidateAsync();
            await SelectedValuesChanged.InvokeAsync(new HashSet<T>(_selectedValues, _comparer));
            if (typeof(T) == typeof(string))
                SetValueAsync((T)(object)Text, updateText: false).AndForget();
            StateHasChanged();
        }

        // Fork (SearchBox): unticking Select all during a search clears the matching items only and keeps the rest.
        private async Task ClearMatchingItemsAsync()
        {
            var matching = _items.Where(x => !x.Disabled && x.Value != null && !IsItemFilteredOut(x)).Select(x => x.Value).ToList();
            var selectedValues = new HashSet<T>(_selectedValues.Where(v => !matching.Contains(v)), _comparer);
            await ApplyMultiSelectionAsync(selectedValues);
        }

        private async Task SelectAllItems()
        {
            if (!MultiSelection)
                return;
            // Fork (SearchBox): during a search, Select all ADDS the matching items to the current selection.
            if (SearchActive)
            {
                var union = new HashSet<T>(_selectedValues, _comparer);
                foreach (var item in _items.Where(x => !x.Disabled && x.Value != null && !IsItemFilteredOut(x)))
                    union.Add(item.Value);
                await ApplyMultiSelectionAsync(union);
                return;
            }
            var selectedValues = new HashSet<T>(_items.Where(x => !x.Disabled && x.Value != null).Select(x => x.Value), _comparer);
            _selectedValues = new HashSet<T>(selectedValues, _comparer);
            if (MultiSelectionTextFunc != null)
            {
                await SetCustomizedTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))),
                    selectedConvertedValues: SelectedValues.Select(x => Converter.Set(x)).ToList(),
                    multiSelectionTextFunc: MultiSelectionTextFunc);
            }
            else
            {
                await SetTextAsync(string.Join(Delimiter, SelectedValues.Select(x => Converter.Set(x))), updateValue: false);
            }
            UpdateSelectAllChecked();
            _selectedValues = selectedValues; // need to force selected values because Blazor overwrites it under certain circumstances due to changes of Text or Value
            await BeginValidateAsync();
            await SelectedValuesChanged.InvokeAsync(SelectedValues);
            if (MultiSelection && typeof(T) == typeof(string))
                SetValueAsync((T)(object)Text, updateText: false).AndForget();
        }

        public void RegisterShadowItem(MudSelectItem<T> item)
        {
            if (item == null || item.Value == null)
                return;
            _shadowLookup[item.Value] = item;
        }

        public void UnregisterShadowItem(MudSelectItem<T> item)
        {
            if (item == null || item.Value == null)
                return;
            _shadowLookup.Remove(item.Value);
        }

        private async Task OnFocusOutAsync(FocusEventArgs focusEventArgs)
        {
            if (_isOpen)
            {
                // Fork (SearchBox): the search box owns the focus while the dropdown is open (it handles the
                // arrows, Enter and Escape itself); pulling it back to the select would steal it from the box.
                if (SearchBoxVisible)
                {
                    await FocusSearchAsync();
                    return;
                }
                // when the menu is open we immediately get back the focus if we lose it (i.e. because of checkboxes in multi-select)
                // otherwise we can't receive key strokes any longer
                await FocusAsync();
            }
        }

        internal Task OnBlurAsync(FocusEventArgs obj)
        {
            return base.OnBlur.InvokeAsync(obj);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing == true)
            {
                if (_keyInterceptor != null)
                {
                    _keyInterceptor.KeyDown -= HandleKeyDown;
                    _keyInterceptor.KeyUp -= HandleKeyUp;

                    if (IsJSRuntimeAvailable)
                    {
                        _keyInterceptor.Dispose();
                    }
                }
            }
        }

        /// <summary>
        /// Fixes issue #4328
        /// Returns true when MultiSelection is true and it has selected values(Since Value property is not used when MultiSelection=true
        /// </summary>
        /// <param name="value"></param>
        /// <returns>True when component has a value</returns>
        protected override bool HasValue(T value)
        {
            if (MultiSelection)
                return SelectedValues?.Any() ?? false;
            else
                return base.HasValue(value);
        }

        public override async Task ForceUpdate()
        {
            await base.ForceUpdate();
            if (MultiSelection == false)
            {
                SelectedValues = new HashSet<T>(_comparer) { Value };
            }
            else
            {
                await SelectedValuesChanged.InvokeAsync(new HashSet<T>(SelectedValues, _comparer));
            }
        }

    }
}
