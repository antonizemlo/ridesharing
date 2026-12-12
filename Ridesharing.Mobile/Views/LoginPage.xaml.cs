namespace Ridesharing.Mobile.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage()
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

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(EmailEntry.Text))
        {
            await DisplayAlertAsync("Uzupełnij dane", "Wpisz adres e-mail.", "OK");
            EmailEntry.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(PasswordEntry.Text))
        {
            await DisplayAlertAsync("Uzupełnij dane", "Wpisz hasło.", "OK");
            PasswordEntry.Focus();
            return;
        }

        Application.Current!.Windows[0].Page = new AppShell();
    }

    private void OnEmailCompleted(object? sender, EventArgs e)
    {
        PasswordEntry.Focus();
    }

    private void OnPasswordCompleted(object? sender, EventArgs e)
    {
        OnLoginClicked(sender, e);
    }

    private void OnPasswordVisibilityTapped(object? sender, TappedEventArgs e)
    {
        PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
        PasswordVisibilityIcon.Text = PasswordEntry.IsPassword ? "◉" : "○";
    }

    private async void OnRegisterTapped(object? sender, TappedEventArgs e)
    {
        await Navigation.PushAsync(new RegisterPage());
    }

    private void OnBrowseTapped(object? sender, TappedEventArgs e)
    {
        Application.Current!.Windows[0].Page = new AppShell();
    }
}
