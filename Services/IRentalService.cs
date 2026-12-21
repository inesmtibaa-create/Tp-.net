using aspcoreFirstApp.ViewModels;

namespace aspcoreFirstApp.Services;

public record RentalResult(bool Success, string? Error = null);

public interface IRentalService
{
    Task<RentalResult> RentAsync(int movieId, int customerId);

    // I.6 / Q4 : traverse deux contextes (Rental -> CinemaRentalDb, Movie -> CinemaDb)
    Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId);
}
