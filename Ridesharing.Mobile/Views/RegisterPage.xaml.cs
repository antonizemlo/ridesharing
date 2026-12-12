namespace Ridesharing.Mobile.Views;

public partial class RegisterPage : ContentPage
{
    public RegisterPage()
    {
        InitializeComponent();
        UpdateThemeIcon();
    }

    private void OnThemeTapped(object? sender, TappedEventArgs e)
    {
        Application.Current!.UserAppTheme = Application.Current!.UserAppTheme == AppTheme.Dark
            ? AppTheme.Light
            : AppTheme.Dark;
        UpdateThemeIcon();
    }

    private void UpdateThemeIcon()
    {
        var isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        ThemeIcon.Text = isDark ? "☀" : "☾";
    }

    private void OnRegisterClicked(object? sender, EventArgs e)
    {
        Application.Current!.Windows[0].Page = new AppShell();
    }

    private async void OnLoginTapped(object? sender, TappedEventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void OnBrowseTapped(object? sender, TappedEventArgs e)
    {
        Application.Current!.Windows[0].Page = new AppShell();
    }
}
