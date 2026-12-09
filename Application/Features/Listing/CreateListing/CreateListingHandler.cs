using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Domain.NotFoundException;

namespace CarShopFinal.Application.Features.Listing.CreateListing;

public class CreateListingHandler
{
    private readonly IListingRepository _listingRepository;
    private readonly ICarRepository _carRepository;

    public CreateListingHandler(IListingRepository listingRepository, ICarRepository carRepository)
    {
        _listingRepository = listingRepository;
        _carRepository = carRepository;
    }

    private async Task<Domain.Models.Car?> GetOwnedCar(Guid carId, Guid sellerId)
    {
        var car = await _carRepository.GetByIdAsync(carId);
        return car?.OwnerSellerId == sellerId ? car : null;
    }

    public async Task<bool> IsOwned(Guid carId, Guid sellerId)
        => await GetOwnedCar(carId, sellerId) is not null;

    public async Task<Guid> Handle(CreateListingCommand request)
    {
        var car = await GetOwnedCar(request.CarId, request.SellerId)
            ?? throw new NotFoundException("Car", request.CarId);

        if (await _listingRepository.HasListingForCar(car.Id))
            throw new InvalidOperationException("This vehicle already has a listing.");

        var listing = new Domain.Models.Listing(request.SellerId, null, car, 0, request.City,
            request.Description, request.CarImages);

        await _listingRepository.CreateListing(listing);
        return listing.Id;
    }
}
