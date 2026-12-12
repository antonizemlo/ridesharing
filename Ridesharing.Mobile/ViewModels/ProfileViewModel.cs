using CommunityToolkit.Mvvm.ComponentModel;

namespace Ridesharing.Mobile.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    [ObservableProperty]
    private string title = "Profil";
}