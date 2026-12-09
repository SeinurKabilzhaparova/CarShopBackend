using CarShopFinal.Domain.Enums;
using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Domain.Models;
using CarShopFinal.Domain.ValueObjects;
using CarShopFinal.Persistance.Context;
using Microsoft.EntityFrameworkCore;

namespace CarShopFinal.Persistance.Seeding;

public class DataSeeder(CarDbContext db, IPasswordHasher hasher)
{
    private sealed record SellerSeed(string Name, string City, SellerKind Kind);
    private sealed record CarSeed(int Index, int Seller, string Brand, string Model,
        int Year, int Mileage, decimal Price, string Fuel, string Transmission);

    private static readonly SellerSeed[] SellerSeeds =
    [
        new("CarShop Demo Prague", "Prague", SellerKind.Dealership),
        new("CarShop Demo Brno", "Brno", SellerKind.Dealership),
        new("Demo private seller", "Ostrava", SellerKind.Private)
    ];

    private static readonly CarSeed[] CarSeeds =
    [
        new(1, 0, "Škoda", "Octavia", 2021, 74000, 389000, "Diesel", "Manual"),
        new(2, 1, "Škoda", "Octavia", 2020, 98000, 339000, "Diesel", "Automatic"),
        new(3, 2, "Škoda", "Octavia", 2022, 47000, 435000, "Petrol", "Automatic"),
        new(4, 0, "Škoda", "Octavia", 2023, 32000, 459000, "Petrol", "Manual"),
        new(5, 0, "Volkswagen", "Golf", 2020, 84000, 329000, "Petrol", "Manual"),
        new(6, 1, "Volkswagen", "Golf", 2021, 61000, 389000, "Petrol", "Automatic"),
        new(7, 2, "Volkswagen", "Golf", 2018, 151000, 245000, "Diesel", "Manual"),
        new(8, 0, "Toyota", "Corolla", 2021, 54000, 425000, "Hybrid", "Automatic"),
        new(9, 1, "Toyota", "Corolla", 2022, 34000, 479000, "Hybrid", "Automatic"),
        new(10, 2, "Toyota", "Corolla", 2019, 101000, 325000, "Petrol", "Manual"),
        new(11, 0, "Tesla", "Model 3", 2022, 42000, 629000, "Electric", "Automatic"),
        new(12, 1, "Tesla", "Model 3", 2021, 69000, 539000, "Electric", "Automatic"),
        new(13, 0, "BMW", "X3", 2020, 96000, 595000, "Diesel", "Automatic"),
        new(14, 1, "BMW", "X3", 2022, 52000, 779000, "Petrol", "Automatic"),
        new(15, 2, "BMW", "X3", 2018, 166000, 429000, "Diesel", "Automatic"),
        new(16, 0, "Hyundai", "i30", 2022, 26000, 355000, "Petrol", "Manual"),
        new(17, 1, "Hyundai", "i30", 2020, 78000, 285000, "Petrol", "Manual"),
        new(18, 0, "Kia", "Ceed", 2019, 94000, 269000, "Petrol", "Manual"),
        new(19, 1, "Kia", "Ceed", 2022, 45000, 375000, "Diesel", "Manual"),
        new(20, 2, "Ford", "Focus", 2018, 115000, 195000, "Petrol", "Manual"),
        new(21, 0, "Ford", "Focus", 2021, 66000, 319000, "Petrol", "Automatic"),
        new(22, 1, "Audi", "A4", 2021, 73000, 539000, "Diesel", "Automatic"),
        new(23, 0, "Audi", "A4", 2019, 112000, 439000, "Petrol", "Automatic"),
        new(24, 1, "Mercedes-Benz", "C 220", 2022, 49000, 715000, "Diesel", "Automatic")
    ];

    public async Task SeedAsync()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Serialize demo seeding across process starts sharing this PostgreSQL database.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(91741062)");

        var sellers = new List<Seller>();
        for (var i = 0; i < SellerSeeds.Length; i++)
        {
            var profile = SellerSeeds[i];
            var email = $"carshop-demo-{i + 1}@example.invalid";
            var user = await db.User.SingleOrDefaultAsync(item => item.email == email);
            if (user is null)
            {
                // Intentionally do not ship a usable password for seeded profiles.
                user = new User(email, hasher.HashPassword(Guid.NewGuid().ToString("N")), "PrivateSeller");
                db.User.Add(user);
            }

            var seller = await db.Sellers.SingleOrDefaultAsync(item => item.UserId == user.Id);
            if (seller is null)
            {
                seller = new Seller(profile.Name, user.Id, profile.City, "Demo inventory (not a real address)",
                    "+420000000000", email, profile.Kind);
                db.Sellers.Add(seller);
            }
            sellers.Add(seller);
        }

        foreach (var sample in CarSeeds)
        {
            var vin = $"ZZZDEMOCAR{sample.Index:D7}";
            if (await db.Cars.AnyAsync(item => item.Vin.Value == vin)) continue;

            var seller = sellers[sample.Seller];
            var car = new Car(sample.Brand, sample.Model, sample.Year, new VIN(vin), new Money(sample.Price, "CZK"),
                sample.Mileage, sample.Fuel, sample.Transmission, seller.Id);
            var listing = new Listing(seller.Id, null, car, 0, SellerSeeds[sample.Seller].City,
                "Fictional demo listing for catalogue testing. Not offered for sale.", []);
            listing.Approve();
            db.Cars.Add(car);
            db.Listings.Add(listing);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
