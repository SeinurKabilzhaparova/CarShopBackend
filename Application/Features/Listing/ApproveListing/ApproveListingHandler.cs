using CarShopFinal.Domain.Interfaces;

namespace CarShopFinal.Application.Features.Listing.ApproveListing;

public class ApproveListingHandler
{
    private readonly IListingRepository _listingRepository;

    public ApproveListingHandler(IListingRepository listingRepository)
    {
        _listingRepository = listingRepository;
    }

    public Task<bool> Handle(ApproveListingCommand command)
        => _listingRepository.TryModerate(command.ListingId, approve: true);
}
