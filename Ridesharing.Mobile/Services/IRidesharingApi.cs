using Refit;

namespace Ridesharing.Mobile.Services
{
    public interface IRidesharingApi
    {
        [Get("/rides")]
        Task<List<string>> GetRides();
    }
}