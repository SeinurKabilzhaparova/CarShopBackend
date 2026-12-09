using CarShopFinal.Domain.Models;

namespace CarShopFinal.Application.Features.Car.CreateCar;

public record CreateCarCommand(Guid OwnerSellerId, string brand, string model, decimal price, string currency, int year, VIN vin,
    int? mileage = null, string? fuelType = null, string? transmission = null);