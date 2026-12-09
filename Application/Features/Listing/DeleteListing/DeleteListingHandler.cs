using CarShopFinal.Domain.Interfaces;

namespace CarShopFinal.Application.Features.Listing.DeleteListing;

public class DeleteListingHandler
{
    private readonly IListingRepository _listingRepository;

    public DeleteListingHandler(IListingRepository listingRepository)
    {
        _listingRepository = listingRepository;
    }

    public Task<bool> Handle(DeleteListingCommand command)
        => _listingRepository.TryDeleteDraft(command.ListingId, command.SellerId);
}
