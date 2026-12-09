using CarShopFinal.Domain.Models;
using CarShopFinal.Domain.ValueObjects;

namespace CarShopFinal.Domain.Interfaces;

public interface IListingRepository
{
    Task<List<CatalogueTerm>> GetPublishedTermsAsync(CancellationToken cancellationToken = default);
    Task<List<Listing>> FindPublishedAsync(CatalogueFilter filter, CancellationToken cancellationToken = default);
    Task CreateListing(Listing listing);
    Task<bool> HasListingForCar(Guid carId);
    Task<List<Listing>> GetModerationQueue(CancellationToken cancellationToken);
    Task<bool> TryModerate(Guid listingId, bool approve);
    Task<bool> TryMarkSold(Guid listingId, Guid sellerId);
    Task<bool> TryUpdateForSeller(Guid listingId, Guid sellerId, string city, string description);
    Task<bool> TryDeleteDraft(Guid listingId, Guid sellerId);
    Task<List<Listing>> GetBySellerId(Guid sellerId);
    Task<Listing?> GetListing(Guid id);
    Task DeleteListing(Listing listing);
    Task UpdateListing(Listing listing);
    Task<List<Listing>> GetListingsByModerationStatus(string moderationStatus);
    Task<List<Listing>> GetListingsByListingStatus(string listingStatus);
    Task<List<Listing>> GetListingsByCity(string city);
    Task<List<Listing>> GetListingsByBrand(string brand);
    Task<List<Listing>> GetListingsByModel(string model);
    Task<List<Listing>> GetListingsByYear(string year);
    Task<List<Listing>> GetListingsByPrice(decimal from, decimal to);
}
