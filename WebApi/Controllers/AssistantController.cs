using System.Text.Json.Serialization;
using CarShopFinal.Application.Features.Listing.GetListings;
using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CarShopFinal.WebApi.Controllers;

[ApiController]
[Route("api/assistant")]
public sealed class AssistantController(GetListingsHandler catalogue, IListingRepository listings, GeminiCatalogClient gemini) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("assistant")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Ask(AssistantQuestion request, CancellationToken cancellationToken)
    {
        var question = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(question) || question.Length > 500)
            return BadRequest(new { message = "Enter a question of 1–500 characters." });

        var language = AssistantSearch.Language(question);
        var topic = AssistantSearch.InformationTopic(question);
        if (topic is not null)
        {
            // Only the canonical term and a curated explanation go to Gemini, never
            // the question text, context or lists of vehicles.
            var explanation = Explain(topic, language);
            if (User.Identity?.IsAuthenticated == true && request.UseGemini)
                explanation = await gemini.ExplainTopicAsync(language, topic, explanation, cancellationToken) ?? explanation;
            return Ok(new AssistantReply(explanation, "information", [], null, null));
        }

        var terms = await listings.GetPublishedTermsAsync(cancellationToken);
        var interpretation = AssistantSearch.Parse(question, terms, request.Context);
        if (interpretation.Filters is not { } filters)
            return Ok(new AssistantReply(Clarify(interpretation.Clarification, language), "clarification", [], null, null));

        var inventory = await catalogue.Handle(filters.ToQuery(), cancellationToken);
        var results = inventory.Select(x => new AssistantListing(x.Id, x.Car.Brand, x.Car.Model, x.Car.Year,
            x.Car.Price.Amount, x.Car.Price.Currency, x.Car.Mileage, x.Car.FuelType, x.Car.Transmission, x.City,
            x.CarImages?.FirstOrDefault(image => !string.IsNullOrWhiteSpace(image)))).ToArray();
        // Keep the first displayed currency when there is no explicit price currency.
        // Never compare numerical prices across currencies.
        var referenceCurrency = filters.Currency ?? results.FirstOrDefault()?.Currency?.ToUpperInvariant();
        var referencePrice = results.Where(x => x.Currency.Equals(referenceCurrency, StringComparison.OrdinalIgnoreCase))
            .Select(x => (decimal?)x.Price).Min();
        var context = new AssistantSearchContext(filters, referencePrice, referenceCurrency);

        string? answer = null;
        if (results.Length > 0 && User.Identity?.IsAuthenticated == true && request.UseGemini)
            answer = await gemini.ExplainAsync(language, results, cancellationToken);

        var fallback = results.Length == 0
            ? Local(language, "No current listings match these filters. Try changing one criterion.",
                "Под эти условия сейчас нет объявлений. Попробуй изменить один из фильтров.",
                "Těmto podmínkám nyní neodpovídá žádný inzerát. Zkus změnit jeden z filtrů.")
            : Local(language, "Here are current listings that match these filters. Open a listing for details or to contact the seller.",
                "Вот актуальные объявления по этим фильтрам. Открой карточку, чтобы узнать детали или написать продавцу.",
                "Tady jsou aktuální nabídky podle těchto filtrů. V detailu najdeš více údajů a kontakt na prodejce.");
        return Ok(new AssistantReply(answer ?? fallback, answer is null ? "catalogue" : "gemini", results, filters, context));
    }

    private static string Clarify(string? reason, string language) => reason switch
    {
        "prior" => Local(language, "What make, model, or budget should I start with?",
            "С какой марки, модели или суммы начнём?", "Jakou značku, model nebo rozpočet mám použít?"),
        "budget" => Local(language, "What maximum price and currency should I use for the cheaper search?",
            "Какую максимальную цену и валюту взять для более дешёвых вариантов?", "Jakou maximální cenu a měnu mám použít pro levnější nabídky?"),
        "criteria" => Local(language, "Tell me a make, model, gearbox, or maximum budget, such as ‘Octavia automatic under 400000 CZK’.",
            "Укажи марку, модель, коробку или бюджет. Например: «Octavia автомат до 400 000 CZK».",
            "Uveď značku, model, převodovku nebo rozpočet, například „Octavia automat do 400 000 Kč“."),
        _ => Local(language, "I can explain car terms such as VIN or search the CarShop catalogue. What would you like to know?",
            "Я могу объяснить автомобильные термины вроде VIN или найти машины в каталоге CarShop. Что тебя интересует?",
            "Mohu vysvětlit pojmy jako VIN nebo vyhledat vůz v katalogu CarShop. Co tě zajímá?")
    };

    private static string Explain(string topic, string language) => topic switch
    {
        "VIN" => Local(language,
            "VIN is the vehicle identification number. On modern cars it has 17 characters and identifies the individual vehicle, not just its model. Match the VIN on the car with the registration documents. It can help you look up history, but does not guarantee a clean record.",
            "VIN — идентификационный номер конкретного автомобиля, а не модели. У современных машин он состоит из 17 символов. Сверь VIN на машине и в документах. По нему можно искать историю авто, но он не гарантирует, что с машиной всё в порядке.",
            "VIN je identifikační číslo konkrétního vozidla, ne modelu. U dnešních aut má 17 znaků. Porovnej VIN na autě s doklady; podle něj lze dohledat historii, ale nezaručuje bezproblémový stav."),
        "mileage" => Local(language,
            "Mileage is the total distance a car has travelled, shown in kilometres on CarShop. Lower mileage is not proof of better condition; compare it with maintenance records and an inspection.",
            "Пробег — расстояние, которое проехала машина. В CarShop он указан в километрах. Низкий пробег не гарантирует хорошее состояние: важны история обслуживания и осмотр.",
            "Nájezd je vzdálenost, kterou auto ujelo. V CarShopu je v kilometrech. Nízký nájezd sám o sobě nezaručuje dobrý stav; zkontroluj servisní historii i stav auta."),
        "transmission" => Local(language,
            "A manual gearbox uses a clutch pedal and the driver selects gears. An automatic changes gears without a clutch pedal. Check how it behaves on a test drive and whether required servicing was done.",
            "В механической коробке водитель сам переключает передачи и работает педалью сцепления. Автомат переключает их без педали сцепления. Перед покупкой проверь работу коробки на тест-драйве и историю её обслуживания.",
            "U manuálu volí převody řidič a ovládá spojku. Automat řadí bez spojkového pedálu. Při zkušební jízdě zkontroluj chování převodovky i servisní historii."),
        "fuel" => Local(language,
            "Fuel type affects how you refuel or charge the car. Petrol and diesel use different fuels, a hybrid combines an engine and electric drive, and a battery electric car charges from a power source. The best fit depends on your trips and charging access.",
            "Тип топлива определяет, чем заправлять или как заряжать машину. Бензин и дизель используют разное топливо, гибрид сочетает двигатель и электротягу, а электромобиль заряжается от сети. Выбирай по своим поездкам и доступу к зарядке.",
            "Druh paliva určuje způsob tankování nebo nabíjení. Benzín a nafta se liší, hybrid spojuje spalovací a elektrický pohon a elektromobil se nabíjí ze sítě. Volba záleží na trasách a přístupu k nabíjení."),
        _ => Local(language,
            "Before buying a used car, match the VIN with its documents, review service records and arrange a test drive and independent inspection. An ad is not a substitute for checking the car.",
            "Перед покупкой машины с пробегом сверь VIN и документы, проверь сервисную историю, договорись о тест-драйве и независимом осмотре. Объявление не заменяет проверку машины.",
            "Před nákupem ojetiny ověř VIN a doklady, projdi servisní historii a domluv zkušební jízdu i nezávislou prohlídku. Inzerát nenahrazuje kontrolu auta.")
    };

    private static string Local(string language, string en, string ru, string cs) => language switch
    {
        "ru" => ru, "cs" => cs, _ => en
    };

    public sealed record AssistantQuestion(string? Message, bool UseGemini = false, AssistantSearchContext? Context = null);
    public sealed record AssistantReply(string Answer, string Mode, IReadOnlyList<AssistantListing> Listings,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AssistantFilters? Filters,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AssistantSearchContext? Context);
}
