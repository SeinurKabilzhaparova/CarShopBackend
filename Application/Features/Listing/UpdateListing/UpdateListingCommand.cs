namespace CarShopFinal.Application.Features.Listing.UpdateListing;

public record UpdateListingCommand(Guid ListingId, Guid SellerId, string City, string Description);
