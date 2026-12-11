using CommunityToolkit.Mvvm.ComponentModel;

namespace Ridesharing.Mobile.ViewModels;

public partial class SearchViewModel : ObservableObject
{
    [ObservableProperty]
    private string title = "Szukaj przejazdu";
}