namespace QuickGrid.Toolkit;

/// <summary>
/// A pager that keeps the page in its <see cref="PaginationState"/> only and never touches the URL, as QuickGrid's
/// own <see cref="Paginator"/> did before .NET 11. It has the same look and the same CSS class names.
/// </summary>
/// <remarks>
/// <see cref="Paginator"/> reads its page from the URL, so a grid opened later on the same address, such as the next
/// drilldown, starts on the page the previous grid was left on. This one always starts on the first page.
/// <para>
/// <see cref="QuickGridWrapper{TGridItem}"/> uses it when <c>UseInMemoryPaginator</c> is set. It also works next to a
/// plain <c>QuickGrid</c>, in place of <c>Paginator</c>. It needs an interactive render mode.
/// </para>
/// </remarks>
public partial class InMemoryPaginator : ComponentBase, IDisposable
{
    private PaginationState? _subscribedState;

    /// <summary>
    /// The state shared with the grid: the same instance that is passed to its <c>Pagination</c> parameter.
    /// </summary>
    [Parameter, EditorRequired] public PaginationState State { get; set; } = default!;

    private bool CanGoBack => State.CurrentPageIndex > 0;
    private bool CanGoForward => State.CurrentPageIndex < State.LastPageIndex;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(State, _subscribedState)) return;

        Unsubscribe();

        _subscribedState = State;
        _subscribedState.TotalItemCountChanged += OnTotalItemCountChanged;
    }

    private Task GoToPageAsync(int pageIndex) => State.SetCurrentPageIndexAsync(pageIndex);

    /// <summary>The grid knows the number of items only after it has loaded them, which is after this renders.</summary>
    private void OnTotalItemCountChanged(object? sender, int? totalItemCount) => _ = InvokeAsync(StateHasChanged);

    private void Unsubscribe()
    {
        if (_subscribedState is null) return;

        _subscribedState.TotalItemCountChanged -= OnTotalItemCountChanged;
    }

    public void Dispose()
    {
        Unsubscribe();

        GC.SuppressFinalize(this);
    }
}