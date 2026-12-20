using Ridesharing.Mobile.ViewModels;

namespace Ridesharing.Mobile.Views;

public partial class SearchPage : ContentPage
{
    public SearchPage(SearchViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}