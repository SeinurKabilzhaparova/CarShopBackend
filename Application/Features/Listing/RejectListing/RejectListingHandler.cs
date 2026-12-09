using CarShopFinal.Domain.Interfaces;

namespace CarShopFinal.Application.Features.Listing.RejectListing;

public class RejectListingHandler
{
    private readonly IListingRepository _listingRepository;

    public RejectListingHandler(IListingRepository listingRepository)
    {
        _listingRepository = listingRepository;
    }

    public Task<bool> Handle(RejectListingCommand command)
        => _listingRepository.TryModerate(command.ListingId, approve: false);
}
