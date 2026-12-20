using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ridesharing.Mobile.Services;

namespace Ridesharing.Mobile.ViewModels;

public partial class SearchViewModel : ObservableObject
{
    private readonly RideService _rideService;

    [ObservableProperty]
    private string title = "Szukaj przejazdu";

    [ObservableProperty]
    private List<string> rides = new();

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string errorMessage = "";

    [ObservableProperty]
    private bool hasError;

    public SearchViewModel(RideService rideService)
    {
        _rideService = rideService;

        LoadRidesCommand.Execute(null);
    }

    [RelayCommand]
    private async Task LoadRidesAsync()
    {
        try
        {
            IsLoading = true;
            ErrorMessage = "";
            HasError = false;

            Rides = await _rideService.GetRidesAsync();
        }
        catch (Exception)
        {
            ErrorMessage = "Nie udało się pobrać przejazdów. Spróbuj ponownie.";
            HasError = true;
        }
        finally
        {
            IsLoading = false;
        }
    }
}