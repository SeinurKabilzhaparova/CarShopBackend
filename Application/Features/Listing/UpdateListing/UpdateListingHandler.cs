using CarShopFinal.Domain.Interfaces;

namespace CarShopFinal.Application.Features.Listing.UpdateListing;

public class UpdateListingHandler
{
    private readonly IListingRepository _listingRepository;

    public UpdateListingHandler(IListingRepository listingRepository)
    {
        _listingRepository = listingRepository;
    }

    public Task<bool> Handle(UpdateListingCommand command)
        => _listingRepository.TryUpdateForSeller(command.ListingId, command.SellerId, command.City, command.Description);
}
