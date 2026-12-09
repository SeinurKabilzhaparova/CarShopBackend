namespace CarShopFinal.Domain.ValueObjects;

public record CatalogueFilter(
    string? City, string? Brand, string? Model, int? Year,
    decimal? PriceFrom, decimal? PriceTo, string? FuelType, string? Transmission,
    int? MileageFrom, int? MileageTo, string? Sort, int? Limit, string? Currency, Guid? ExcludeId
);

public sealed record CatalogueTerm(string Brand, string Model, string City, string? FuelType, string? Transmission);
