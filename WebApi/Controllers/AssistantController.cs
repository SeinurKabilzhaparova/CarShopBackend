using System.Globalization;
using System.Text.RegularExpressions;
using CarShopFinal.Application.Features.Listing.GetListings;
using CarShopFinal.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CarShopFinal.WebApi.Controllers;

[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(GetListingsHandler catalogue, GeminiCatalogClient gemini) : ControllerBase
{
    private static readonly Regex Budget = new(@"(?:under|max(?:imum)?|до|do|budget)\s*[:=]?\s*(?<amount>[0-9][0-9 .,]{0,14})\s*(?<suffix>k\b|тыс\.?|tis\.?)?", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    [HttpPost]
    [EnableRateLimiting("assistant")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Ask(AssistantQuestion request, CancellationToken cancellationToken)
    {
        var question = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(question) || question.Length > 500)
            return BadRequest(new { message = "Enter a question of 1–500 characters." });

        var inventory = (await catalogue.Handle(new GetListingsQuery(Limit: 300)))
            .Select(x => new AssistantListing(x.Id, x.Car.Brand, x.Car.Model, x.Car.Year,
                x.Car.Price.Amount, x.Car.Price.Currency, x.Car.Mileage, x.Car.FuelType, x.Car.Transmission, x.City))
            .ToArray();

        static bool Mentions(string text, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var start = 0;
            while (start < text.Length)
            {
                var i = text.IndexOf(value, start, StringComparison.OrdinalIgnoreCase);
                if (i < 0) return false;
                var end = i + value.Length;
                if ((i == 0 || !char.IsLetterOrDigit(text[i - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
                    return true;
                start = i + 1;
            }
            return false;
        }

        var brands = inventory.Select(x => x.Brand).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => Mentions(question, x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var models = inventory.Where(x => brands.Count == 0 || brands.Contains(x.Brand))
            .Select(x => x.Model).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => Mentions(question, x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fuels = inventory.Select(x => x.FuelType).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => Mentions(question, x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var gearboxes = inventory.Select(x => x.Transmission).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => Mentions(question, x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var match = Budget.Match(question);
        var raw = match.Groups["amount"].Value.Trim().Replace(" ", "").Replace(",", "").Replace(".", "");
        var ceiling = decimal.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            ? amount * (match.Groups["suffix"].Success ? 1000 : 1)
            : (decimal?)null;
        var currency = Mentions(question, "EUR") || question.Contains('€') ? "EUR"
            : Mentions(question, "USD") || question.Contains('$') ? "USD" : "CZK";

        var results = inventory.Where(x => (brands.Count == 0 || brands.Contains(x.Brand)) &&
            (models.Count == 0 || models.Contains(x.Model)) &&
            (fuels.Count == 0 || x.FuelType is not null && fuels.Contains(x.FuelType)) &&
            (gearboxes.Count == 0 || x.Transmission is not null && gearboxes.Contains(x.Transmission)) &&
            (ceiling is null || (x.Currency.Equals(currency, StringComparison.OrdinalIgnoreCase) && x.Price <= ceiling)))
            .Take(6).ToArray();

        string? answer = null;
        if (User.Identity?.IsAuthenticated == true && request.UseGemini)
            answer = await gemini.ExplainAsync(question, results, cancellationToken);

        var fallback = results.Length == 0
            ? "No current listings match the recognized criteria. Try a different model or a wider budget."
            : brands.Count + models.Count + fuels.Count + gearboxes.Count == 0 && ceiling is null
                ? "Here are some current listings. For a narrower search, tell me the make, model, gearbox, or a maximum budget like ‘under 300000 CZK’."
                : "Here are the current listings matching the criteria I recognized. Open a listing for details or to contact the seller.";

        return Ok(new { answer = answer ?? fallback, mode = answer is null ? "catalogue" : "gemini", listings = results });
    }

    public sealed record AssistantQuestion(string? Message, bool UseGemini = false);
}
