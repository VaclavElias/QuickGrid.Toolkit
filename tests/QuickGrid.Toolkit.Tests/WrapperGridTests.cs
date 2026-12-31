using Microsoft.AspNetCore.Components;

namespace QuickGrid.Toolkit.Tests;

public class WrapperGridTests
{
    // Covers both halves in one test, because the switch belongs to the whole test process.
    [Fact]
    public void KeepSortInMemory_NeedsButtonHeaders_AndReplacesTheNavigationManager()
    {
        var grid = new WrapperGrid<string>();

        Assert.Throws<InvalidOperationException>(grid.KeepSortInMemory);

        AppContext.SetSwitch(WrapperGrid<string>.UrlSwitchName, false);

        try
        {
            // Throws MissingMethodException when QuickGrid no longer has the private NavigationManager property.
            grid.KeepSortInMemory();
        }
        finally
        {
            AppContext.SetSwitch(WrapperGrid<string>.UrlSwitchName, true);
        }
    }

    [Fact]
    public void InMemoryNavigationManager_KeepsTheAddressAndTellsTheGrid()
    {
        var navigation = new InMemoryNavigationManager();
        string? location = null;
        navigation.LocationChanged += (_, args) => location = args.Location;

        navigation.NavigateTo(navigation.GetUriWithQueryParameter("sort", "Consultant"));

        Assert.EndsWith("?sort=Consultant", navigation.Uri);
        Assert.Equal(navigation.Uri, location);
    }
}