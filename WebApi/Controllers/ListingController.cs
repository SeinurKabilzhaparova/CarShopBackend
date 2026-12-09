using System.Security.Claims;
using CarShopFinal.Application.Features.Listing.ApproveListing;
using CarShopFinal.Application.Features.Listing.CreateListing;
using CarShopFinal.Application.Features.Listing.DeleteListing;
using CarShopFinal.Application.Features.Listing.GetListingById;
using CarShopFinal.Application.Features.Listing.GetListings;
using CarShopFinal.Application.Features.Listing.RejectListing;
using CarShopFinal.Application.Features.Listing.UpdateListing;
using CarShopFinal.Domain.Enums;
using CarShopFinal.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarShopFinal.WebApi.Controllers;

[ApiController]
[Route("api/listing")]
public class ListingController : ControllerBase
{
    private readonly CreateListingHandler _createListingHandler;
    private readonly GetListingsHandler _getListingsHandler;
    private readonly GetListingByIdHandler _getListingByIdHandler;
    private readonly ApproveListingHandler _approveListingHandler;
    private readonly RejectListingHandler _rejectListingHandler;
    private readonly DeleteListingHandler _deleteListingHandler;
    private readonly UpdateListingHandler _updateListingHandler;
    private readonly IFileService _fileService;
    private readonly ISellerRepository _sellers;
    private readonly IListingRepository _listings;

    public ListingController(
        CreateListingHandler createListingHandler,
        GetListingsHandler getListingsHandler,
        GetListingByIdHandler getListingByIdHandler,
        ApproveListingHandler approveListingHandler,
        RejectListingHandler rejectListingHandler,
        DeleteListingHandler deleteListingHandler,
        UpdateListingHandler updateListingHandler,
        IFileService fileService,
        ISellerRepository sellers,
        IListingRepository listings)
    {
        _createListingHandler = createListingHandler;
        _getListingsHandler = getListingsHandler;
        _getListingByIdHandler = getListingByIdHandler;
        _approveListingHandler = approveListingHandler;
        _rejectListingHandler = rejectListingHandler;
        _deleteListingHandler = deleteListingHandler;
        _updateListingHandler = updateListingHandler;
        _fileService = fileService;
        _sellers = sellers;
        _listings = listings;
    }

    [Authorize]
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> CreateListing([FromForm] CreateListingRequest request, IFormFileCollection photos)
    {
        var seller = await GetCurrentSeller();
        if (seller is null) return Forbid();
        if (!await _createListingHandler.IsOwned(request.CarId, seller.Id)) return NotFound();
        if (await _listings.HasListingForCar(request.CarId))
            return Conflict(new ProblemDetails { Detail = "This vehicle already has a listing." });

        var fileNames = new List<string>();
        foreach (var photo in photos)
        {
            var fileName = await _fileService.SaveFileAsync(photo.OpenReadStream(), photo.FileName);
            fileNames.Add(fileName);
        }

        var command = new CreateListingCommand(seller.Id, request.CarId, request.City, request.Description, fileNames);
        var id = await _createListingHandler.Handle(command);
        return Ok(id);
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMyListings()
    {
        var seller = await GetCurrentSeller();
        if (seller is null) return NotFound();

        return Ok(await _listings.GetBySellerId(seller.Id));
    }

    [HttpGet]
    public async Task<IActionResult> GetListings(
        [FromQuery] string? city,
        [FromQuery] string? brand,
        [FromQuery] string? model,
        [FromQuery] int? year,
        [FromQuery] decimal? priceFrom,
        [FromQuery] decimal? priceTo,
        [FromQuery] string? fuelType,
        [FromQuery] string? transmission,
        [FromQuery] int? mileageFrom,
        [FromQuery] int? mileageTo,
        [FromQuery] string? sort,
        [FromQuery] int? limit,
        [FromQuery] string? currency,
        [FromQuery] Guid? excludeId,
        CancellationToken cancellationToken)
    {
        if (priceFrom < 0 || priceTo < 0 || priceFrom > priceTo ||
            mileageFrom < 0 || mileageTo < 0 || mileageFrom > mileageTo ||
            limit is < 1 or > 300 ||
            (currency is not null && (currency.Length != 3 || currency.Any(letter => !char.IsAsciiLetter(letter)))))
            return BadRequest(new { message = "Invalid catalogue filter range." });

        var listings = await _getListingsHandler.Handle(
            new GetListingsQuery(city, brand, model, year, priceFrom, priceTo, fuelType,
                transmission, mileageFrom, mileageTo, sort, limit, currency, excludeId), cancellationToken);
        return Ok(listings);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetListing(Guid id, [FromServices] IAuthorizationService authorization)
    {
        var listing = await _getListingByIdHandler.Handle(new GetListingByIdQuery(id));
        if (listing is null) return NotFound();

        // Sold listings remain accessible by their old links, while unpublished drafts
        // are visible only to the owner or a configured moderator.
        if (listing.ListingStatus == ListingStatus.Draft)
        {
            var seller = await GetCurrentSeller();
            if (listing.SellerId != seller?.Id &&
                !(await authorization.AuthorizeAsync(User, "ModerateListings")).Succeeded)
                return NotFound();
        }

        return Ok(listing);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateListing(Guid id, [FromBody] UpdateListingRequest request)
    {
        var listing = await GetOwnedListing(id);
        if (listing is null) return NotFound();
        if (listing.ListingStatus == ListingStatus.Sold)
            return Conflict(new ProblemDetails { Detail = "A sold listing cannot be edited." });
        if (listing.City == request.City && listing.Description == request.Description)
            return NoContent();

        return await _updateListingHandler.Handle(new UpdateListingCommand(id, listing.SellerId, request.City, request.Description))
            ? NoContent()
            : Conflict(new ProblemDetails { Detail = "The listing changed; reload it and try again." });
    }

    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteListing(Guid id)
    {
        var listing = await GetOwnedListing(id);
        if (listing is null) return NotFound();

        return await _deleteListingHandler.Handle(new DeleteListingCommand(id, listing.SellerId))
            ? NoContent()
            : Conflict(new ProblemDetails { Detail = "Only drafts without conversations can be deleted." });
    }

    [Authorize]
    [HttpPut("{id:guid}/sold")]
    public async Task<IActionResult> MarkSold(Guid id)
    {
        var listing = await GetOwnedListing(id);
        if (listing is null) return NotFound();
        if (listing.ListingStatus == ListingStatus.Sold) return NoContent();

        return await _listings.TryMarkSold(id, listing.SellerId)
            ? NoContent()
            : Conflict(new ProblemDetails { Detail = "Only published listings can be marked sold." });
    }

    private async Task<CarShopFinal.Domain.Models.Seller?> GetCurrentSeller()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return null;

        return await _sellers.GetSellerByUserId(userId);
    }

    private async Task<CarShopFinal.Domain.Models.Listing?> GetOwnedListing(Guid id)
    {
        var seller = await GetCurrentSeller();
        if (seller is null) return null;

        var listing = await _getListingByIdHandler.Handle(new GetListingByIdQuery(id));
        return listing?.SellerId == seller.Id ? listing : null;
    }

    [Authorize(Policy = "ModerateListings")]
    [HttpGet("moderation/queue")]
    public async Task<IActionResult> GetModerationQueue(CancellationToken cancellationToken)
        => Ok(await _listings.GetModerationQueue(cancellationToken));


    [Authorize(Policy = "ModerateListings")]
    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> ApproveListing(Guid id)
    {
        if (await _listings.GetListing(id) is null) return NotFound();
        return await _approveListingHandler.Handle(new ApproveListingCommand(id))
            ? NoContent()
            : Conflict(new ProblemDetails { Detail = "Only pending drafts can be moderated." });
    }

    [Authorize(Policy = "ModerateListings")]
    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> RejectListing(Guid id)
    {
        if (await _listings.GetListing(id) is null) return NotFound();
        return await _rejectListingHandler.Handle(new RejectListingCommand(id))
            ? NoContent()
            : Conflict(new ProblemDetails { Detail = "Only pending drafts can be moderated." });
    }
}

public record CreateListingRequest(Guid CarId, string City, string Description);

public record UpdateListingRequest(string City, string Description);
