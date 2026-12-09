using System.Security.Claims;
using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Application.Features.Car.CreateCar;
using CarShopFinal.Application.Features.Car.GetAllCars;
using CarShopFinal.Application.Features.Car.GetFilteredCar;
using CarShopFinal.Application.Features.Car.GetSingleCar;
using CarShopFinal.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarShopFinal.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CarsController : ControllerBase
{
    private readonly CreateCarHandler _createCarHandler;
    private readonly GetFilteredCarHandler _getFilteredCarHandler;
    private readonly GetAllCarsHandler _getAllCarsHandler;
    private readonly GetSingleCarHandler _getSingleCarHandler;
    private readonly ISellerRepository _sellers;

    public CarsController(
        CreateCarHandler createCarHandler,
        GetFilteredCarHandler getFilteredCarHandler,
        GetAllCarsHandler getAllCarsHandler,
        GetSingleCarHandler getSingleCarHandler,
        ISellerRepository sellers)
    {
        _createCarHandler = createCarHandler;
        _getFilteredCarHandler = getFilteredCarHandler;
        _getAllCarsHandler = getAllCarsHandler;
        _getSingleCarHandler = getSingleCarHandler;
        _sellers = sellers;
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateCar([FromBody] CreateCarRequest request)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Forbid();
        var seller = await _sellers.GetSellerByUserId(userId);
        if (seller is null) return Forbid();

        var command = new CreateCarCommand(seller.Id, request.Brand, request.Model, request.Price, request.Currency, request.Year, new VIN(request.Vin),
            request.Mileage, request.FuelType, request.Transmission);
        var carId = await _createCarHandler.Handle(command);
        return Ok(carId);
    }

    [HttpGet]
    public async Task<IActionResult> GetAllCars()
    {
        var cars = await _getAllCarsHandler.Handle(new GetAllCarsQuery());
        return Ok(cars);
    }

    [HttpGet("filter")]
    public async Task<IActionResult> GetFilteredCars([FromQuery] string status)
    {
        var cars = await _getFilteredCarHandler.Handle(new GetFilteredCarQuery(status));
        return Ok(cars);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetCar(Guid id)
    {
        var car = await _getSingleCarHandler.Handle(new GetSingleCarQuery(id));
        if (car is null) return NotFound();
        return Ok(car);
    }

    // Vehicle edits and sales must go through the seller listing workflow.
}

public record CreateCarRequest(string Brand, string Model, decimal Price, string Currency, int Year, string Vin,
    int? Mileage = null, string? FuelType = null, string? Transmission = null);
