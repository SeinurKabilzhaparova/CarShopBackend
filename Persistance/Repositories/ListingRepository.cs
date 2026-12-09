using CarShopFinal.Domain.Enums;
using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Domain.Models;
using CarShopFinal.Domain.ValueObjects;
using CarShopFinal.Persistance.Context;
using Microsoft.EntityFrameworkCore;

namespace CarShopFinal.Persistance.Repositories;

public class ListingRepository:IListingRepository
{
    private readonly CarDbContext _db;
    public ListingRepository(CarDbContext db)
    {
        _db = db;
    }
    
    private IQueryable<Listing> PublishedInventory() =>
        _db.Listings.AsNoTracking().Where(listing => listing.ListingStatus == ListingStatus.Published
            && listing.Status == ModerationStatus.Approved
            && listing.Car.Status == CarStatus.InStock);

    public Task<List<CatalogueTerm>> GetPublishedTermsAsync(CancellationToken cancellationToken = default) =>
        PublishedInventory()
            .Select(item => new CatalogueTerm(item.Car.Brand, item.Car.Model, item.City, item.Car.FuelType, item.Car.Transmission))
            .Distinct().ToListAsync(cancellationToken);

    public Task<List<Listing>> FindPublishedAsync(CatalogueFilter filter, CancellationToken cancellationToken = default)
    {
        IQueryable<Listing> query = PublishedInventory().Include(listing => listing.Car);
        if (filter.ExcludeId is { } excluded) query = query.Where(item => item.Id != excluded);
        if (!string.IsNullOrEmpty(filter.Currency)) query = query.Where(item => item.Car.Price.Currency.ToUpper() == filter.Currency);
        if (filter.City is { } city) query = query.Where(item => EF.Functions.Collate(item.City.Trim(), "und-x-icu").ToLower() == city);
        if (filter.Brand is { } brand) query = query.Where(item => EF.Functions.Collate(item.Car.Brand.Trim(), "und-x-icu").ToLower() == brand);
        if (filter.Model is { } model) query = query.Where(item => EF.Functions.Collate(item.Car.Model.Trim(), "und-x-icu").ToLower() == model);
        if (filter.Year is { } year) query = query.Where(item => item.Car.Year == year);
        if (filter.PriceFrom is { } min) query = query.Where(item => item.Car.Price.Amount >= min);
        if (filter.PriceTo is { } max) query = query.Where(item => item.Car.Price.Amount <= max);
        if (filter.FuelType is { } fuel) query = query.Where(item => item.Car.FuelType != null && EF.Functions.Collate(item.Car.FuelType, "und-x-icu").ToLower() == fuel);
        if (filter.Transmission is { } transmission) query = query.Where(item => item.Car.Transmission != null && EF.Functions.Collate(item.Car.Transmission, "und-x-icu").ToLower() == transmission);
        if (filter.MileageFrom is { } minKm) query = query.Where(item => item.Car.Mileage >= minKm);
        if (filter.MileageTo is { } maxKm) query = query.Where(item => item.Car.Mileage <= maxKm);

        var sorted = filter.Sort switch
        {
            "price-asc" => query.OrderBy(item => item.Car.Price.Currency).ThenBy(item => item.Car.Price.Amount),
            "price-desc" => query.OrderBy(item => item.Car.Price.Currency).ThenByDescending(item => item.Car.Price.Amount),
            "year-asc" => query.OrderBy(item => item.Car.Year),
            "year-desc" => query.OrderByDescending(item => item.Car.Year),
            "mileage-asc" => query.OrderBy(item => item.Car.Mileage == null).ThenBy(item => item.Car.Mileage),
            "mileage-desc" => query.OrderBy(item => item.Car.Mileage == null).ThenByDescending(item => item.Car.Mileage),
            _ => query.OrderByDescending(item => item.CreatedAt)
        };
        var results = sorted.ThenBy(item => item.Id);
        return (filter.Limit is int limit ? results.Take(limit) : results).ToListAsync(cancellationToken);
    }

    public Task<bool> HasListingForCar(Guid carId)
        => _db.Listings.AnyAsync(listing => listing.CarId == carId);

    public async Task CreateListing(Listing listing)
    {
        await _db.Listings.AddAsync(listing);
        await _db.SaveChangesAsync();
    }

    public Task<List<Listing>> GetModerationQueue(CancellationToken cancellationToken)
    {
        return _db.Listings.AsNoTracking().Include(l => l.Car)
            .Where(l => l.ListingStatus == ListingStatus.Draft && l.Status == null)
            .OrderBy(l => l.CreatedAt).ThenBy(l => l.Id)
            .Take(100).ToListAsync(cancellationToken);
    }

    public async Task<bool> TryModerate(Guid listingId, bool approve)
    {
        var moderated = approve ? ModerationStatus.Approved : ModerationStatus.Rejected;
        var state = approve ? ListingStatus.Published : ListingStatus.Draft;
        return await _db.Listings
            .Where(l => l.Id == listingId && l.ListingStatus == ListingStatus.Draft && l.Status == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(l => l.Status, (ModerationStatus?)moderated)
                .SetProperty(l => l.ListingStatus, state)
                .SetProperty(l => l.UpdatedAt, (DateTime?)DateTime.UtcNow)) == 1;
    }

    public async Task<bool> TryMarkSold(Guid listingId, Guid sellerId)
    {
        return await _db.Listings
            .Where(l => l.Id == listingId && l.SellerId == sellerId && l.ListingStatus == ListingStatus.Published)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(l => l.ListingStatus, ListingStatus.Sold)
                .SetProperty(l => l.UpdatedAt, (DateTime?)DateTime.UtcNow)) == 1;
    }

    public async Task<bool> TryUpdateForSeller(Guid listingId, Guid sellerId, string city, string description)
    {
        return await _db.Listings
            .Where(l => l.Id == listingId && l.SellerId == sellerId && l.ListingStatus != ListingStatus.Sold)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(l => l.City, city)
                .SetProperty(l => l.Description, description)
                .SetProperty(l => l.Status, (ModerationStatus?)null)
                .SetProperty(l => l.ListingStatus, ListingStatus.Draft)
                .SetProperty(l => l.UpdatedAt, (DateTime?)DateTime.UtcNow)) == 1;
    }

    public async Task<bool> TryDeleteDraft(Guid listingId, Guid sellerId)
    {
        return await _db.Listings
            .Where(l => l.Id == listingId && l.SellerId == sellerId && l.ListingStatus == ListingStatus.Draft
                && !_db.ChatMessages.Any(message => message.listingID == l.Id))
            .ExecuteDeleteAsync() == 1;
    }

    public async Task<List<Listing>> GetBySellerId(Guid sellerId)
    {
        return await _db.Listings.AsNoTracking()
            .Where(listing => listing.SellerId == sellerId)
            .Include(listing => listing.Car)
            .OrderByDescending(listing => listing.CreatedAt)
            .ToListAsync();
    }

    public async Task<Listing?> GetListing(Guid id)
    {
        return await _db.Listings.Include(s => s.Car).FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task DeleteListing(Listing listing)
    {
        _db.Listings.Remove(listing);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateListing(Listing listing)
    { 
        _db.Listings.Update(listing);
        await _db.SaveChangesAsync();
    }

    public async Task<List<Listing>> GetListingsByModerationStatus(string moderationStatus)
    {
        var status = Enum.Parse<ModerationStatus>(moderationStatus, ignoreCase: true);
        return await _db.Listings.Where(s => s.Status == status).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByListingStatus(string listingStatus)
    {
        var status = Enum.Parse<ListingStatus>(listingStatus, ignoreCase: true);
        return await _db.Listings.Include(s => s.Car).Where(s => s.ListingStatus == status).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByCity(string city)
    {
        return await _db.Listings.Where(s => s.City == city).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByBrand(string brand)
    {
        return await _db.Listings.Include(s => s.Car).Where(s => s.Car.Brand == brand).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByModel(string model)
    {
        return await _db.Listings.Include(s => s.Car).Where(s => s.Car.Model == model).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByYear(string year)
    {
        var yearInt = int.Parse(year);
        return await _db.Listings.Include(s => s.Car).Where(s => s.Car.Year == yearInt).ToListAsync();
    }

    public async Task<List<Listing>> GetListingsByPrice(decimal from, decimal to)
    {
        return await _db.Listings.Where(s => s.Car.Price.Amount >= from && s.Car.Price.Amount <= to).ToListAsync();
    }
}
