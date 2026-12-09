namespace CarShopFinal.Application.Features.Listing.GetListings;

public record GetListingsQuery(
    string? City = null,
    string? Brand = null,
    string? Model = null,
    int? Year = null,
    decimal? PriceFrom = null,
    decimal? PriceTo = null,
    string? FuelType = null,
    string? Transmission = null,
    int? MileageFrom = null,
    int? MileageTo = null,
    string? Sort = null,
    int? Limit = null,
    string? Currency = null,
    Guid? ExcludeId = null
);
