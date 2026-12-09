using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Domain.ValueObjects;

namespace CarShopFinal.Application.Features.Listing.GetListings;

public class GetListingsHandler(IListingRepository listingRepository)
{
    public Task<List<Domain.Models.Listing>> Handle(GetListingsQuery query, CancellationToken cancellationToken = default)
    {
        static string? Normalize(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

        var filter = new CatalogueFilter(
            Normalize(query.City), Normalize(query.Brand), Normalize(query.Model), query.Year,
            query.PriceFrom, query.PriceTo, Normalize(query.FuelType), Normalize(query.Transmission),
            query.MileageFrom, query.MileageTo, Normalize(query.Sort),
            query.Limit is int limit ? Math.Clamp(limit, 1, 300) : null,
            query.Currency?.Trim().ToUpperInvariant(), query.ExcludeId);

        return listingRepository.FindPublishedAsync(filter, cancellationToken);
    }
}
