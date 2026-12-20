namespace Ridesharing.Mobile.Services
{
    public class RideService
    {
        private readonly IRidesharingApi _api;

        public RideService(IRidesharingApi api)
        {
            _api = api;
        }

        public async Task<List<string>> GetRidesAsync()
        {
            return await _api.GetRides();
        }
    }
}