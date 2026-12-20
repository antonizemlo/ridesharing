using Ridesharing.Mobile.Views;

namespace Ridesharing.Mobile;

public partial class AppShell : Shell
{
    public AppShell(SearchPage searchPage)
    {
        InitializeComponent();

        SearchShellContent.Content = searchPage;
    }
}