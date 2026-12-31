using System.Runtime.CompilerServices;

namespace QuickGrid.Toolkit;

/// <summary>
/// The grid inside <see cref="QuickGridWrapper{TGridItem}"/>: a <see cref="QuickGrid{TGridItem}"/> that can keep its
/// sort to itself. Without <see cref="UseInMemorySort"/> it behaves exactly like <c>QuickGrid</c>.
/// </summary>
/// <remarks>
/// From .NET 11 <c>QuickGrid</c> always writes its sort to the URL and has no setting for it. This gives the grid an
/// address of its own through the private <c>NavigationManager</c> property of <c>QuickGrid</c>. That property is not
/// public API: <c>WrapperGridTests</c> fails if an update of QuickGrid renames it.
/// </remarks>
[CascadingTypeParameter(nameof(TGridItem))]
public class WrapperGrid<TGridItem> : QuickGrid<TGridItem>
{
    internal const string UrlSwitchName = "Microsoft.AspNetCore.Components.QuickGrid.EnableUrlBasedQuickGridNavigationAndSorting";

    private bool _isInitialized;

    /// <summary>
    /// Keeps the sort in this grid instead of the URL. Read once, when the grid is created.
    /// </summary>
    [Parameter] public bool UseInMemorySort { get; set; }

    public override Task SetParametersAsync(ParameterView parameters)
    {
        // Before the first parameters reach QuickGrid, because it reads the address as soon as it initializes.
        if (!_isInitialized)
        {
            _isInitialized = true;

            if (parameters.GetValueOrDefault<bool>(nameof(UseInMemorySort)))
            {
                KeepSortInMemory();
            }
        }

        return base.SetParametersAsync(parameters);
    }

    internal void KeepSortInMemory()
    {
        // As links, the headers would lead the browser to the private address.
        if (!AppContext.TryGetSwitch(UrlSwitchName, out var isEnabled) || isEnabled)
        {
            throw new InvalidOperationException(
                $"{nameof(UseInMemorySort)} needs sort headers that are buttons. Add this at the top of Program.cs: "
                + $"AppContext.SetSwitch(\"{UrlSwitchName}\", false);");
        }

        SetNavigationManager(this, new InMemoryNavigationManager());
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_NavigationManager")]
    private static extern void SetNavigationManager(QuickGrid<TGridItem> grid, NavigationManager navigationManager);
}