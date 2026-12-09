using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CarShopFinal.Domain.ValueObjects;

namespace CarShopFinal.Application.Features.Listing.GetListings;

public sealed record AssistantFilters(string? Brand = null, string? Model = null, string? City = null,
    int? Year = null, string? FuelType = null, string? Transmission = null,
    decimal? PriceFrom = null, decimal? PriceTo = null, int? MileageFrom = null, int? MileageTo = null,
    string? Sort = null, string? Currency = null, Guid? ExcludeId = null)
{
    public GetListingsQuery ToQuery() => new(City, Brand, Model, Year, PriceFrom, PriceTo, FuelType,
        Transmission, MileageFrom, MileageTo, Sort, 3, Currency, ExcludeId);

    public AssistantFilters Sanitize() => new(Short(Brand), Short(Model), Short(City),
        Year is >= 1886 and <= 2100 ? Year : null, Short(FuelType), Short(Transmission),
        PriceFrom is >= 0 and <= 1000000000 ? PriceFrom : null,
        PriceTo is >= 0 and <= 1000000000 ? PriceTo : null,
        MileageFrom is >= 0 and <= 10000000 ? MileageFrom : null,
        MileageTo is >= 0 and <= 10000000 ? MileageTo : null,
        Sort is "price-asc" or "price-desc" or "year-asc" or "year-desc" or "mileage-asc" or "mileage-desc" ? Sort : null,
        Currency is "CZK" or "EUR" or "USD" ? Currency : null, ExcludeId);

    private static string? Short(string? value) => string.IsNullOrWhiteSpace(value) || value.Length > 100 ? null : value.Trim();
}

public sealed record AssistantSearchContext(AssistantFilters? Filters, decimal? ReferencePrice = null, string? ReferenceCurrency = null);
public sealed record SearchInterpretation(AssistantFilters? Filters, string? Clarification = null);

public static class AssistantSearch
{
    private const string Number = @"(?<number>(?:[0-9]{1,3}(?:[ ,.][0-9]{3})+|[0-9]{1,9})(?:[,.][0-9]{1,2})?)\s*(?<scale>k\b|тыс\b|tis\b)?";
    private static readonly Regex Ceiling = Rx(@"\b(?:under|below|max(?:imum)?|budget|up to|less than|до|не дороже|бюджет|do|maximalne|rozpocet)\s*[:=]?\s*(?:[$€]\s*)?" + Number);
    private static readonly Regex Floor = Rx(@"\b(?:from|at least|от|od|minimalne)\s*(?:[$€]\s*)?" + Number);
    private static readonly Regex Mileage = Rx(Number + @"\s*(?:km|км|kilomet(?:res|ers|ru))\b");
    private static readonly Regex MinimumMileage = Rx(@"\b(?:over|above|from|at least|от|свыше|более|od|alespon|minimalne|vice nez)\s*$");
    private static readonly Regex Year = Rx(@"\b(?<year>(?:19|20)[0-9]{2})\s*(?:year|model year|года|г\.\b|rocnik)?\b");
    private static readonly Regex Definition = Rx(@"\b(?:what (?:is|are|does|do)|how (?:does|do)|what'?s|what (?:should|to) (?:check|look)|(?:explain|define)|difference between|что (?:такое|значит)|что проверить|как работает|в ч[её]м разница|объясни|co (?:to je|je|znamena|zkontrolovat)|jaky je rozdil|vysvetli|rozdil mezi)\b");
    private static readonly Regex Cheaper = Rx(@"\b(?:cheaper|less expensive|дешевле|подешевле|levnejsi|levneji)\b");
    private static readonly Regex Discovery = Rx(@"\b(?:cars?|vehicles?|show|find|search|offer|listings?|any available|покажи|найди|машин[уыа]?|авто|объявлени[яей]|najdi|ukaz|hledam|chci|auta?|nabidk[uy])\b");
    private static readonly Regex Russian = Rx(@"[а-яё]");
    private static readonly Regex English = Rx(@"\b(?:find|show|what|under|below|cheaper|gearbox|mileage|used car)\b");
    private static readonly Regex Czech = Rx(@"[áčďéěíňóřšťúůýž]|\b(?:co|najdi|ukaz|hledam|chci|levnejsi|rozpocet|prevodovka|do\s+[0-9])\b");

    private static Regex Rx(string value) => new(value, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static string Language(string question) =>
        Russian.IsMatch(question) ? "ru" : English.IsMatch(question) ? "en" : Czech.IsMatch(question) ? "cs" : "en";

    public static string? InformationTopic(string question)
    {
        var normalized = Fold(question);
        if (normalized.Trim('?', '.', ' ', '!') is "vin" or "вин") return "VIN";
        if (!Definition.IsMatch(normalized)) return null;
        if (Mentions(normalized, "VIN") || Mentions(normalized, "вин")) return "VIN";
        if (Any(normalized, "mileage", "odometer", "пробег", "najezd", "tachometr")) return "mileage";
        if (Any(normalized, "transmission", "gearbox", "коробка", "автомат", "prevodovka", "automat")) return "transmission";
        if (Any(normalized, "diesel", "petrol", "hybrid", "electric", "fuel", "дизель", "гибрид", "топливо", "бензин", "nafta", "benzin", "hybridni", "palivo", "elektromobil")) return "fuel";
        if (Any(normalized, "car", "vehicle", "used car", "машина", "автомобиль", "auto", "vozidlo", "ojetina")) return "inspection";
        return null;
    }

    public static SearchInterpretation Parse(string question, IReadOnlyList<CatalogueTerm> terms, AssistantSearchContext? context)
    {
        var q = Fold(question);
        var previous = context?.Filters?.Sanitize();
        var brand = MatchTerm(q, terms.Select(x => x.Brand));
        var model = MatchTerm(q, terms.Where(x => brand is null || x.Brand.Equals(brand, StringComparison.OrdinalIgnoreCase)).Select(x => x.Model));
        if (model is not null && brand is null)
        {
            var modelBrands = terms.Where(x => x.Model.Equals(model, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Brand).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
            if (modelBrands.Length == 1) brand = modelBrands[0];
        }
        var city = MatchTerm(q, terms.Select(x => x.City)) ?? (Any(q, "praha", "прага", "праге") ? "Prague" : null);
        var fuel = MatchTerm(q, terms.Select(x => x.FuelType))
            ?? Alias(q, ("Diesel", ["diesel", "дизель", "nafta"]), ("Petrol", ["petrol", "gasoline", "бензин", "benzin"]),
                ("Electric", ["electric", "электро", "elektricke"]), ("Hybrid", ["hybrid", "гибрид", "hybridni"]));
        var transmission = MatchTerm(q, terms.Select(x => x.Transmission))
            ?? Alias(q, ("Automatic", ["automatic", "auto gearbox", "автомат", "автомате", "автоматом", "автоматическая", "автоматической", "акпп", "automat", "automaticka"]),
                ("Manual", ["manual", "механика", "механике", "механикой", "механическая", "механической", "мкпп", "manualni", "manualem"]));
        var ceiling = ReadPrice(Ceiling, q);
        var floor = ReadPrice(Floor, q);
        // Currency is explicit if mentioned. It cannot silently change on a follow-up.
        var explicitCurrency = q.Contains('€') || Any(q, "EUR", "euro", "евро") ? "EUR"
            : q.Contains('$') || Any(q, "USD", "долларов") ? "USD"
            : Any(q, "CZK", "kc", "корун", "крон") ? "CZK" : null;
        int? mileageFrom = null;
        int? mileageTo = null;
        foreach (Match mileageMatch in Mileage.Matches(q))
        {
            if (ReadAmount(mileageMatch) is not { } km || km > 10000000) continue;
            if (MinimumMileage.IsMatch(q[..mileageMatch.Index]))
                mileageFrom = (int)km;
            else
                mileageTo = (int)km;
        }
        var yearMatch = Year.Match(q);
        int? year = yearMatch.Success && IsYear(q, yearMatch)
            ? int.Parse(yearMatch.Groups["year"].Value, CultureInfo.InvariantCulture) : null;
        var cheaper = Cheaper.IsMatch(q);
        var recognized = brand is not null || model is not null || city is not null || fuel is not null ||
            transmission is not null || ceiling is not null || floor is not null || mileageFrom is not null || mileageTo is not null ||
            year is not null || explicitCurrency is not null;
        var continueSearch = previous is not null && (cheaper ||
            (brand is null && model is null && recognized) ||
            (brand is not null && brand.Equals(previous.Brand, StringComparison.OrdinalIgnoreCase) &&
                (model is null || model.Equals(previous.Model, StringComparison.OrdinalIgnoreCase))));
        if (!recognized && !cheaper)
            return new(null, Discovery.IsMatch(q) ? "criteria" : "scope");
        if (cheaper && previous is null)
            return new(null, "prior");
        if (cheaper && ceiling is null && ((brand is not null && !brand.Equals(previous?.Brand, StringComparison.OrdinalIgnoreCase)) ||
            (model is not null && !model.Equals(previous?.Model, StringComparison.OrdinalIgnoreCase))))
            return new(null, "budget");
        var defaults = continueSearch ? previous! : new AssistantFilters();
        var currency = explicitCurrency ?? defaults.Currency;
        var resetBudget = explicitCurrency is not null && defaults.Currency is not null
            && explicitCurrency != defaults.Currency;
        var filters = defaults with
        {
            Brand = brand ?? defaults.Brand, Model = model ?? defaults.Model, City = city ?? defaults.City,
            Year = year ?? defaults.Year, FuelType = fuel ?? defaults.FuelType,
            Transmission = transmission ?? defaults.Transmission,
            PriceFrom = floor ?? (resetBudget ? null : defaults.PriceFrom), PriceTo = ceiling ?? (resetBudget ? null : defaults.PriceTo),
            MileageFrom = mileageFrom ?? defaults.MileageFrom,
            MileageTo = mileageTo ?? defaults.MileageTo,
            Currency = currency ?? (ceiling is not null || floor is not null ? "CZK" : null)
        };
        if (cheaper)
        {
            if (explicitCurrency is not null && context?.ReferenceCurrency != explicitCurrency && ceiling is null)
                return new(null, "budget");
            if (ceiling is null && context?.ReferencePrice is > 0 and <= 1000000000 &&
                context.ReferenceCurrency is "CZK" or "EUR" or "USD" &&
                (filters.Currency is null || filters.Currency == context.ReferenceCurrency))
            {
                var strictCeiling = decimal.Ceiling(context.ReferencePrice.Value * 100) / 100 - 0.01m;
                filters = filters with
                {
                    PriceTo = Math.Min(filters.PriceTo ?? decimal.MaxValue, strictCeiling),
                    Currency = context.ReferenceCurrency
                };
            }
            else if (ceiling is null)
                return new(null, "budget");
            filters = filters with { Sort = "price-asc" };
        }
        if (filters.PriceFrom > filters.PriceTo || filters.MileageFrom > filters.MileageTo)
            return new(null, "budget");
        return new(filters.Sanitize());
    }

    private static string? MatchTerm(string text, IEnumerable<string?> terms) => terms
        .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(x => Mentions(text, x)).OrderByDescending(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();

    private static string? Alias(string q, params (string Canonical, string[] Forms)[] aliases) =>
        aliases.FirstOrDefault(x => Any(q, x.Forms)).Canonical;

    private static bool Any(string text, params string[] terms) => terms.Any(term => Mentions(text, term));

    private static bool Mentions(string text, string term)
    {
        var word = Fold(term);
        for (var start = 0; start < text.Length && word.Length > 0;)
        {
            var index = text.IndexOf(word, start, StringComparison.Ordinal);
            if (index < 0) break;
            var end = index + word.Length;
            if ((index == 0 || !char.IsLetterOrDigit(text[index - 1])) &&
                (end == text.Length || !char.IsLetterOrDigit(text[end]))) return true;
            start = index + 1;
        }
        return false;
    }

    private static string Fold(string value)
    {
        var builder = new StringBuilder(value.Length);
        var latinBase = false;
        foreach (var character in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                if (!latinBase) builder.Append(character);
                continue;
            }
            latinBase = char.IsAsciiLetter(character);
            builder.Append(character);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant().Replace('\u00a0', ' ');
    }

    private static decimal? ReadPrice(Regex pattern, string q)
    {
        foreach (Match match in pattern.Matches(q))
        {
            var remaining = q[(match.Index + match.Length)..].TrimStart();
            if (remaining.StartsWith("km") || remaining.StartsWith("км")) continue;
            var amount = ReadAmount(match);
            if (amount is >= 0 and <= 1000000000) return amount;
        }
        return null;
    }

    private static decimal? ReadAmount(Match match)
    {
        if (!match.Success) return null;
        var raw = match.Groups["number"].Value.Replace(" ", "");
        var lastSeparator = Math.Max(raw.LastIndexOf('.'), raw.LastIndexOf(','));
        var decimalDigits = lastSeparator >= 0 && raw.Length - lastSeparator - 1 is 1 or 2;
        var clean = decimalDigits
            ? raw[..lastSeparator].Replace(".", "").Replace(",", "") + "." + raw[(lastSeparator + 1)..]
            : raw.Replace(".", "").Replace(",", "");
        return decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            ? value * (match.Groups["scale"].Success ? 1000 : 1)
            : null;
    }

    private static bool IsYear(string q, Match match)
    {
        var before = q[..match.Index].TrimEnd();
        var after = q[(match.Index + 4)..].TrimStart();
        // Don't confuse 2000 EUR / under 2000 / 2 020 000 with a vehicle model year.
        return !Rx(@"(?:under|below|max|budget|до|do|from|от|od|[0-9])$").IsMatch(before)
            && !Rx(@"^(?:[0-9.,]|czk\b|eur\b|usd\b|kc\b|km\b|км\b|€|\$)").IsMatch(after);
    }
}
