namespace Ridesharing.Mobile.Services
{
    public class MockRidesharingApi : IRidesharingApi
    {
        public Task<List<string>> GetRides()
        {
            var rides = new List<string>
            {
                "Białystok → Warszawa",
                "Warszawa → Kraków",
                "Białystok → Gdańsk",
                "Kraków → Wrocław"
            };

            return Task.FromResult(rides);
        }
    }
}