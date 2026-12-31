namespace QuickGrid.Toolkit.Core;

/// <summary>
/// An address that exists only for one grid. QuickGrid keeps its sort in the address it is given, so a grid with its
/// own address remembers its own sort and leaves the browser's address and history alone.
/// </summary>
internal sealed class InMemoryNavigationManager : NavigationManager
{
    private const string Address = "http://grid.invalid/";

    public InMemoryNavigationManager() => Initialize(Address, Address);

    protected override void NavigateToCore(string uri, NavigationOptions options)
    {
        Uri = ToAbsoluteUri(uri).ToString();

        NotifyLocationChanged(isInterceptedLink: false);
    }
}