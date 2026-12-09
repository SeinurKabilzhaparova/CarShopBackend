namespace CarShopFinal.Application.Features.Listing.DeleteListing;

public record DeleteListingCommand(Guid ListingId, Guid SellerId);
