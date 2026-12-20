using Microsoft.Extensions.Logging;
using Ridesharing.Mobile.Services;
using Ridesharing.Mobile.ViewModels;
using Ridesharing.Mobile.Views;

namespace Ridesharing.Mobile
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();

            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // ViewModels
            builder.Services.AddTransient<SearchViewModel>();
            builder.Services.AddTransient<MyRidesViewModel>();
            builder.Services.AddTransient<ProfileViewModel>();

            // Pages
            builder.Services.AddTransient<SearchPage>();

            // Shell
            builder.Services.AddSingleton<AppShell>();

            // API
            #if DEBUG
                        builder.Services.AddSingleton<IRidesharingApi, MockRidesharingApi>();
            #else
            builder.Services.AddRefitClient<IRidesharingApi>()
                .ConfigureHttpClient(client =>
                {
                    client.BaseAddress = new Uri("https://example.com");
                });
            #endif

            builder.Services.AddSingleton<RideService>();

            #if DEBUG
            builder.Logging.AddDebug();
            #endif

            return builder.Build();
        }
    }
}