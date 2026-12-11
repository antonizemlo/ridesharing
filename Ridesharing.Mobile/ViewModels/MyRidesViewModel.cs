using CommunityToolkit.Mvvm.ComponentModel;

namespace Ridesharing.Mobile.ViewModels;

public partial class MyRidesViewModel : ObservableObject
{
    [ObservableProperty]
    private string title = "Moje przejazdy";
}