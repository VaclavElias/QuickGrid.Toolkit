using Microsoft.AspNetCore.Components.Forms;
using QuickGrid.Toolkit.Builders;
using System.Globalization;
using System.Net;

namespace QuickGrid.Toolkit;

/// <summary>
/// Builds and holds the column set for a grid: the <c>Add*</c> methods are the API a page uses to describe its
/// columns, and <see cref="Columns"/> is what the renderer reads back.
/// </summary>
/// <remarks>
/// Every <c>Add*</c> method returns the <see cref="DynamicColumn{TGridItem}"/> it created, so a column that needs
/// further configuration - or that a footer needs to refer to - can be captured at the point it is declared
/// instead of being looked up afterwards by title:
/// <code>
/// var amount = columns.AddStyledNumber&lt;decimal&gt;(p => p.Amount, "Amount", format: "N0");
///
/// columns.AddFooterColumnWithSum(amount);
/// </code>
/// The return value is safe to ignore; a call used as a plain statement behaves exactly as it did before.
/// </remarks>
public class ColumnManager<TGridItem>
{
    private readonly ColumnBuilder<TGridItem> _columnBuilder = new();

    public bool IsIndexColumn { get; set; } = true;

    /// <summary>
    /// Which value natures the styled number columns in this manager mark up with
    /// <c>&lt;span content="positive|negative|zero"&gt;</c>. Defaults to <see cref="GridValueStyles.All"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Clearing a flag stops the marker being emitted, so the value renders as plain text - nothing has to unstyle
    /// it in CSS. Set it at any point: it is read as each cell renders, so it applies to columns added before it.
    /// </para>
    /// <para>
    /// This is a property of the column set, not of a grid: two grids sharing one manager necessarily share it. To
    /// give them different styling, build the columns a second time into a second manager and set this on it.
    /// <see cref="AddRange"/> is <em>not</em> a shortcut for that - a cloned column shares the render delegate of
    /// the column it was copied from, so it keeps the styling of the manager that built it.
    /// </para>
    /// </remarks>
    public GridValueStyles ValueStyles
    {
        get => _columnBuilder.ValueStyles;
        set => _columnBuilder.ValueStyles = value;
    }
    public List<DynamicColumn<TGridItem>> Columns { get; } = [];
    public List<FooterColumn<IEnumerable<TGridItem>>> FooterColumns { get; } = [];

    /// <summary>
    /// Returns visible columns
    /// </summary>
    public IEnumerable<DynamicColumn<TGridItem>> Get() => Columns.Where(w => w.Visible);

    /// <summary>
    /// Adds a pre-built column, filling in its title and property name if they were left blank and giving it its
    /// sequential <see cref="DynamicColumn{TGridItem}.Id"/>.
    /// </summary>
    /// <param name="column">The column to add. <see langword="null"/> is ignored.</param>
    /// <returns>The column that was added, or <see langword="null"/> if <paramref name="column"/> was null.</returns>
    public DynamicColumn<TGridItem>? Add(DynamicColumn<TGridItem>? column = default)
    {
        if (column == null) return null;

        if (string.IsNullOrWhiteSpace(column.Title))
            column.Title = ExpressionHelper.GetPropertyName<TGridItem, object>(column.Property) ?? "Title n/a";

        if (string.IsNullOrEmpty(column.PropertyName))
            column.PropertyName = ExpressionHelper.GetSafePropertyName<TGridItem, object>(column.Property);

        Columns.Add(column);

        column.Id = Columns.Count;

        return column;
    }

    /// <summary>
    /// Adds a copy of each of the given columns to this manager, giving every copy a correct sequential ID.
    /// The typical source is another manager's <see cref="Columns"/> - a shared set of columns reused across grids.
    /// </summary>
    /// <remarks>
    /// <para>Each column is <see cref="DynamicColumn{TGridItem}.Clone">cloned</see> before it is added, so the
    /// source keeps its own <c>Id</c> and <c>Visible</c> state. Without that, adding the same column instance to a
    /// second manager would renumber it in the first, and hiding a column in one grid would hide it in every grid
    /// built from the same source - a shared column set is only safe to reuse because of this copy.</para>
    /// <para><strong>Important:</strong> Do not use <c>Columns.AddRange</c> directly. It adds the original
    /// instances and bypasses the ID, title and property-name initialization performed by
    /// <see cref="Add(DynamicColumn{TGridItem}?)"/>.</para>
    /// </remarks>
    /// <param name="columns">The columns to copy in. Null entries are ignored.</param>
    /// <seealso cref="Add(DynamicColumn{TGridItem}?)"/>
    public void AddRange(IEnumerable<DynamicColumn<TGridItem>> columns)
    {
        foreach (var column in columns)
        {
            Add(column?.Clone());
        }
    }

    public DynamicColumn<TGridItem> Add<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        ColumnInfo columnInfo,
        string? format = null,
        Align align = Align.Left,
        CellStyleMap<TValue>? cellStyle = null,
        GridSort<TGridItem>? sortBy = null,
        bool visible = true,
        string? propertyName = null)
    {
        return Add(expression, columnInfo.Title, columnInfo.FullTitle, format, columnInfo.Class, align, cellStyle, sortBy, visible, propertyName ?? columnInfo.PropertyName);
    }

    /// <summary>
    /// Adds a column to the grid based on a specified expression.
    /// </summary>
    /// <param name="expression">An expression to determine the property of the grid item to display.</param>
    /// <param name="title">The title of the column. If null or whitespace, the property name is used.</param>
    /// <param name="format">The format string for IFormattable values.</param>
    public DynamicColumn<TGridItem> Add<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? format = null,
        string? @class = null,
        Align align = Align.Left,
        CellStyleMap<TValue>? cellStyle = null,
        GridSort<TGridItem>? sortBy = null,
        bool visible = true,
        string? propertyName = null,
        bool? addToContent = null)
    {
        var column = _columnBuilder.BuildSimpleColumn(
            expression, title, fullTitle, format, @class, align, cellStyle, sortBy, visible, propertyName, addToContent);
        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddSimple<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        ColumnInfo columnInfo,
        string? format = null,
        Align align = Align.Left,
        CellStyleMap<TValue>? cellStyle = null,
        GridSort<TGridItem>? sortBy = null,
        bool visible = true,
        string? propertyName = null)
    {
        return Add(expression, columnInfo, format, align, cellStyle, sortBy, visible, propertyName);
    }

    /// <summary>
    /// Adds a simple column to the grid based on a specified expression.
    /// </summary>
    /// <param name="expression">An expression to determine the property of the grid item to display.</param>
    /// <param name="title">The title of the column. If null or whitespace, the property name is used.</param>
    /// <param name="format">The format string for IFormattable values.</param>
    public DynamicColumn<TGridItem> AddSimple<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? format = null,
        string? @class = null,
        Align align = Align.Left,
        CellStyleMap<TValue>? cellStyle = null,
        GridSort<TGridItem>? sortBy = null,
        bool visible = true,
        string? propertyName = null,
        bool? addToContent = null)
    {
        return Add(expression, title, fullTitle, format, @class, align, cellStyle, sortBy, visible, propertyName, addToContent);
    }

    // ToDo: Rename to AddDate()
    public DynamicColumn<TGridItem> AddSimpleDate<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? format = "dd/MM/yyyy",
        string? @class = null,
        Align align = Align.Center,
        CellStyleMap<TValue>? cellStyle = null,
        bool visible = true)
            => AddSimple(expression, title, fullTitle, format, @class, align, cellStyle, visible: visible);

    public DynamicColumn<TGridItem> AddAction(Expression<Func<TGridItem, object?>> expression, ColumnInfo columnInfo, Align align = Align.Left, GridSort<TGridItem>? sortBy = null,
        bool visible = true, Func<TGridItem, Task>? onClick = null)
    {
        return AddAction(expression, columnInfo.Title, columnInfo.FullTitle, align, columnInfo.Class, sortBy, visible, onClick, columnInfo.PropertyName);
    }

    public DynamicColumn<TGridItem> AddAction(Expression<Func<TGridItem, object?>> expression, string? title = null, string? fullTitle = null, Align align = Align.Left, string? @class = null, GridSort<TGridItem>? sortBy = null,
        bool visible = true, Func<TGridItem, Task>? onClick = null, string? propertyName = null)
    {
        var column = _columnBuilder.BuildActionColumn(expression, title, fullTitle, align, @class, sortBy, visible, onClick, propertyName);
        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddAction(
        string staticContent,
        string? title = null,
        Align align = Align.Left,
        string? @class = null,
        Func<TGridItem, Task>? onClick = null,
        Expression<Func<TGridItem, bool>>? enabled = null)
    {
        var column = _columnBuilder.BuildStaticActionColumn(staticContent, title, align, @class, onClick, enabled);
        Add(column);

        return column;
    }

    // Note: these overloads are deliberately NOT merged into one generic AddNumber<TValue>. A generic parameter
    // of type Expression<Func<TGridItem, TValue?>> cannot infer TValue from a non-nullable property such as
    // `s => s.Count` (int), so every such call site would have to name the type argument explicitly.
    // The signatures are kept identical to each other so the same arguments work whatever the numeric type.

    /// <summary>
    /// Adds a right-aligned decimal column to the grid.
    /// </summary>
    /// <param name="format">Format string applied with the invariant culture.</param>
    /// <param name="propertyName">Property name used when exporting selected columns.</param>
    public DynamicColumn<TGridItem> AddNumber(Expression<Func<TGridItem, decimal?>> expression, string? title = null, string? fullTitle = null, string format = "N0", string? @class = null, Align align = Align.Right, bool visible = true, string? propertyName = null, bool? calculateTotal = null)
    {
        var column = _columnBuilder.BuildNumberColumn(expression, title, fullTitle, format, @class, align, visible, propertyName, calculateTotal);
        Add(column);

        return column;
    }

    /// <summary>
    /// Adds a right-aligned double column to the grid.
    /// </summary>
    /// <param name="format">Format string applied with the invariant culture.</param>
    /// <param name="propertyName">Property name used when exporting selected columns.</param>
    public DynamicColumn<TGridItem> AddNumber(Expression<Func<TGridItem, double?>> expression, string? title = null, string? fullTitle = null, string format = "N0", string? @class = null, Align align = Align.Right, bool visible = true, string? propertyName = null, bool? calculateTotal = null)
    {
        var column = _columnBuilder.BuildNumberColumn(expression, title, fullTitle, format, @class, align, visible, propertyName, calculateTotal);
        Add(column);

        return column;
    }

    /// <summary>
    /// Adds a right-aligned int column to the grid.
    /// </summary>
    /// <param name="format">Format string applied with the invariant culture.</param>
    /// <param name="propertyName">Property name used when exporting selected columns.</param>
    public DynamicColumn<TGridItem> AddNumber(Expression<Func<TGridItem, int?>> expression, string? title = null, string? fullTitle = null, string format = "N0", string? @class = null, Align align = Align.Right, bool visible = true, string? propertyName = null, bool? calculateTotal = null)
    {
        var column = _columnBuilder.BuildNumberColumn(expression, title, fullTitle, format, @class, align, visible, propertyName, calculateTotal);
        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddStyledNumber<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        ColumnInfo columnInfo,
        string format = "N0",
        Align align = Align.Right,
        bool visible = true,
        CellStyleMap<TValue>? cellStyle = null,
        Func<TGridItem, Task>? onClick = null,
        bool? calculateTotal = null) where TValue : struct, IFormattable
        => AddStyledNumber(expression, columnInfo.Title, columnInfo.FullTitle, format, columnInfo.Class, align, visible, cellStyle, onClick, columnInfo.PropertyName, calculateTotal);

    public DynamicColumn<TGridItem> AddStyledNumber<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        string? title = null,
        string? fullTitle = null,
        string format = "N0",
        string? @class = null,
        Align align = Align.Right,
        bool visible = true,
        CellStyleMap<TValue>? cellStyle = null,
        Func<TGridItem, Task>? onClick = null,
        string? propertyName = null,
        bool? calculateTotal = null) where TValue : struct, IFormattable
    {
        var column = _columnBuilder.BuildStyledNumberColumn(
            expression, title, fullTitle, format, @class, align, visible, cellStyle, onClick, propertyName, calculateTotal);
        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddTickColumn(
        Expression<Func<TGridItem, object?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? @class = null,
        Align align = Align.Center,
        bool visible = true,
        string? trueClass = null,
        string? falseClass = null,
        bool showOnlyTrue = false,
        Func<TGridItem, Task>? onClick = null)
    {
        var column = new TickPropertyColumn<TGridItem>()
        {
            Property = expression,
            Title = title,
            FullTitle = fullTitle,
            ColumnType = typeof(TickColumn<TGridItem>),
            Align = align,
            ShowOnlyTrue = showOnlyTrue,
            TrueClass = trueClass,
            FalseClass = falseClass,
            Class = @class,
            OnActionAsync = onClick,
            Visible = visible
        };

        Add(column);

        return column;
    }

    /// <summary>
    /// Adds a switch bound to a boolean value, with a callback for when the user flips it.
    /// </summary>
    /// <param name="onChange">
    /// Called with the row's item when the switch changes; set the new value on the item here. It runs inside
    /// the grid and not as an event handler of the page, so the page is not re-rendered afterwards: call
    /// <c>StateHasChanged</c> in it when something outside the grid shows the value.
    /// </param>
    public DynamicColumn<TGridItem> AddToggleColumn(
        Expression<Func<TGridItem, object?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? @class = "text-center",
        Align align = Align.Center,
        Func<TGridItem, Task>? onChange = null)
    {
        DynamicColumn<TGridItem> column = new()
        {
            Property = expression,
            Title = title,
            FullTitle = fullTitle,
            ColumnType = typeof(ToggleColumn<TGridItem>),
            Align = align,
            Class = @class,
            OnActionAsync = onChange
        };

        Add(column);

        return column;
    }

    /// <summary>
    /// Adds a checkbox column bound to <see cref="ISelectionDto.IsSelected"/>, for grids that act on the selected rows
    /// (see <c>IsSelection</c> on the grid). Rows that do not implement <see cref="ISelectionDto"/> get an empty cell.
    /// </summary>
    /// <param name="title">The column header.</param>
    /// <param name="onSelectionChanged">Called after a row is ticked or unticked, for example to re-render the page.</param>
    public DynamicColumn<TGridItem> AddSelection(string title = "S", Action<TGridItem>? onSelectionChanged = null)
    {
        DynamicColumn<TGridItem> column = new()
        {
            Title = title,
            FullTitle = "Select",
            ChildContent = (item) => (builder) =>
            {
                if (item is not ISelectionDto dto) return;

                // The span is there to stop the click: ticking a row must not also run a row click handler.
                builder.OpenElement(0, "span");
                builder.AddEventStopPropagationAttribute(1, "onclick", true);
                builder.OpenComponent<InputCheckbox>(2);
                builder.AddAttribute(3, "Value", BindConverter.FormatValue(dto.IsSelected));
                builder.AddAttribute(4, "ValueExpression", (Expression<Func<bool>>)(() => dto.IsSelected));
                builder.AddAttribute(5, "ValueChanged", EventCallback.Factory.Create<bool>(dto, value =>
                {
                    dto.IsSelected = value;
                    onSelectionChanged?.Invoke(item);
                }));
                builder.CloseComponent();
                builder.CloseElement();
            },
            ColumnType = typeof(TemplateColumn<TGridItem>),
            Align = Align.Center,
            SortBy = GridSort<TGridItem>.ByAscending(p => p == null ? default : ((ISelectionDto)p).IsSelected),
        };

        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddImageColumn(Expression<Func<TGridItem, object?>> expression, string? title = null, Align align = Align.Center, string? @class = null)
    {
        DynamicColumn<TGridItem> column = new() { Property = expression, ColumnType = typeof(ImageColumn<TGridItem>), Title = title, Align = align, Class = @class };

        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddTemplateColumn(RenderFragment<TGridItem> childContent, string? title = null, string? fullTitle = null, Align align = Align.Center, GridSort<TGridItem>? sortBy = null, string? cssClass = null)
    {
        DynamicColumn<TGridItem> column = new() { ChildContent = childContent, ColumnType = typeof(TemplateColumn<TGridItem>), Title = title, Align = align, FullTitle = fullTitle, SortBy = sortBy, Class = cssClass };

        Add(column);

        return column;
    }

    public DynamicColumn<TGridItem> AddIndexColumn(string title = "#", Align align = Align.Center)
    {
        DynamicColumn<TGridItem> column = new() { ColumnType = typeof(EmptyColumn<TGridItem>), Title = title, Align = align, Class = "index-column" };

        Add(column);

        return column;
    }

    /// <summary>
    /// Returns a copy of <see cref="Columns"/> in which every column is an independent
    /// <see cref="DynamicColumn{TGridItem}.Clone">clone</see>, so the copies can be filtered, re-titled or toggled
    /// without touching the columns this manager renders. Useful for building a detached selection list from the
    /// grid's own column set.
    /// </summary>
    /// <remarks>
    /// Each clone carries the full state of its original - including <c>Class</c>, <c>Align</c>, <c>SortBy</c>,
    /// <c>PropertyName</c> and the tick/toggle column subtypes - and is shallow in the sense described on
    /// <see cref="DynamicColumn{TGridItem}.Clone"/>.
    /// </remarks>
    public List<DynamicColumn<TGridItem>> SimpleClone() => Columns.ConvertAll(s => s.Clone());

    /// <summary>
    /// Adds a footer cell holding a fixed, pre-computed value. The value is rendered once and does not
    /// change as the grid is searched or filtered.
    /// </summary>
    /// <param name="id">The <see cref="DynamicColumn{TGridItem}.Id"/> of the column this footer cell sits under.</param>
    /// <param name="value">The value to render. <see cref="IFormattable"/> values are formatted with <paramref name="format"/> using the invariant culture.</param>
    /// <param name="format">Optional format string applied to <paramref name="value"/>.</param>
    /// <param name="class">Optional CSS class for the generated <c>&lt;td&gt;</c>.</param>
    public void AddFooterColumn(
        int id,
        object? value,
        string? format = null,
        string? @class = null,
        Align align = Align.Left,
        bool visible = true)
    {
        FooterColumn<IEnumerable<TGridItem>> column = new()
        {
            Id = id,
            Format = format,
            Class = @class,
            Align = align,
            Visible = visible,
        };

        var displayValue = BuildDisplayValue(value, format);

        column.Content = BuildFooterCell(displayValue, column.Class);

        FooterColumns.Add(column);
    }

    /// <summary>
    /// Adds a footer cell whose value is calculated from the rows currently shown in the grid.
    /// </summary>
    /// <remarks>
    /// The expression is compiled once, then re-evaluated every time the footer is rendered, so the
    /// result follows the active quick search or filter.
    /// </remarks>
    /// <param name="id">The <see cref="DynamicColumn{TGridItem}.Id"/> of the column this footer cell sits under.</param>
    /// <param name="expression">An aggregation over the displayed rows, for example <c>items =&gt; items.Sum(i =&gt; i.Amount)</c>.</param>
    /// <param name="format">Optional format string applied to the result.</param>
    /// <param name="class">Optional CSS class for the generated <c>&lt;td&gt;</c>.</param>
    public void AddFooterColumn<TValue>(
        int id,
        Expression<Func<IEnumerable<TGridItem>, TValue?>> expression,
        string? format = null,
        string? @class = null,
        Align align = Align.Left,
        bool visible = true)
    {
        FooterColumn<IEnumerable<TGridItem>> column = new()
        {
            Id = id,
            Format = format,
            Class = @class,
            Align = align,
            Visible = visible,
        };

        var compiledExpression = expression.Compile();

        column.StringContent = (item) =>
        {
            if (item == null) return null;

            var value = compiledExpression.Invoke(item);

            var displayValue = BuildDisplayValue(value, format);

            return BuildFooterCell(displayValue, column.Class);
        };

        FooterColumns.Add(column);
    }

    /// <summary>
    /// Adds a footer cell that sums <paramref name="column"/> over the rows currently shown in the grid,
    /// reusing the column's own CSS class so the total lines up with the cells above it.
    /// </summary>
    /// <remarks>
    /// The sum is re-evaluated every time the footer is rendered, so it follows the active quick search or
    /// filter. The column must expose a <see cref="DynamicColumn{TGridItem}.Property"/> whose values convert
    /// to <see cref="decimal"/>.
    /// </remarks>
    /// <param name="column">The column to total. Its <see cref="DynamicColumn{TGridItem}.Id"/> decides where the footer cell lands.</param>
    /// <param name="removeClass">
    /// Optional CSS class to strip from the column's class when styling the footer cell, for example a per-cell
    /// colour that should not repeat on the totals row. Ignored when null or empty.
    /// </param>
    /// <exception cref="InvalidOperationException">The column has no <see cref="DynamicColumn{TGridItem}.Property"/> to sum.</exception>
    public void AddFooterColumnWithSum(DynamicColumn<TGridItem> column, string? removeClass = null)
    {
        var compiledProperty = column.GetCompiledProperty()
            ?? throw new InvalidOperationException($"Column '{column.Title}' has no Property, so it cannot be summed.");

        AddFooterColumn(
            column.Id,
            items => items.Sum(item => Convert.ToDecimal(compiledProperty(item))),
            format: "N0",
            @class: string.IsNullOrEmpty(removeClass) ? column.Class : column.Class?.Replace(removeClass, "").Trim()
        );
    }

    /// <summary>
    /// Adds a markup column that renders raw HTML content from the expression value, with an optional click handler.
    /// </summary>
    /// <param name="expression">An expression returning HTML markup to render in the cell.</param>
    /// <param name="onClick">Optional async click handler; when provided, the cell content is wrapped in a clickable div.</param>
    public DynamicColumn<TGridItem> AddMarkup<TValue>(
        Expression<Func<TGridItem, TValue?>> expression,
        string? title = null,
        string? fullTitle = null,
        string? @class = null,
        Align align = Align.Left,
        GridSort<TGridItem>? sortBy = null,
        bool visible = true,
        Func<TGridItem, Task>? onClick = null,
        string? propertyName = null)
    {
        var column = _columnBuilder.BuildMarkupColumn(
            expression, title, fullTitle, @class, align, sortBy, visible, onClick, propertyName);
        Add(column);

        return column;
    }

    private static string BuildDisplayValue(object? value, string? format)
    {
        if (value is null)
            return string.Empty;
        else if (value is IFormattable formattableValue)
            return formattableValue.ToString(format, CultureInfo.InvariantCulture);
        else
            return $"{value}";
    }

    // The footer is injected via tfoot.innerHTML on the JS side, so both the value and the class must be
    // HTML-encoded here; they may carry caller-supplied data.
    private static string BuildFooterCell(string? value, string? cssClass)
    {
        var classAttribute = string.IsNullOrWhiteSpace(cssClass)
            ? string.Empty
            : $" class=\"{WebUtility.HtmlEncode(cssClass)}\"";

        return $"<td{classAttribute}>{WebUtility.HtmlEncode(value)}</td>";
    }
}