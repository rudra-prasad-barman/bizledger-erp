using System.Globalization;
using System.Text.RegularExpressions;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using BizLedger.Web.Services;

namespace BizLedger.Web.Controllers;

[AllowAnonymous]
public sealed class PortfolioContentController : Controller
{
    private const int MaxMessagesPerIpPerHour = 5;
    private static readonly Regex PhonePattern = new(@"^\+?[0-9][0-9 \-]{8,16}$", RegexOptions.Compiled);
    private static readonly Regex RegistrationPattern =
        new(@"^[A-Z]{2}\s?\d{1,2}\s?[A-Z]{0,3}\s?\d{3,4}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly IAuthService _authService;
    private readonly IPortfolioContentService _portfolioContentService;
    private readonly ILogger<PortfolioContentController> _logger;

    public PortfolioContentController(
        IAuthService authService,
        IPortfolioContentService portfolioContentService,
        ILogger<PortfolioContentController> logger)
    {
        _authService = authService;
        _portfolioContentService = portfolioContentService;
        _logger = logger;
    }

    [HttpGet("/Portfolio/Content")]
    public async Task<IActionResult> Content([FromServices] IMemoryCache cache)
    {
        var payload = await PublicPortfolioCache.GetOrCreateAsync(cache, async () =>
        {
            var company = (await _authService.GetActiveCompaniesAsync()).FirstOrDefault();
            var content = company is null
                ? PortfolioContentDefaults.Create()
                : await _portfolioContentService.GetAsync(company.CompanyId);

            // Owner request: the public website shows no phone / WhatsApp number and no vehicle
            // registration numbers. They stay in Admin > Portfolio but are never sent to visitors.
            content.Business.PhoneDisplay = string.Empty;
            content.Business.WhatsappNumber = string.Empty;
            for (var i = 0; i < content.Fleet.Count; i++)
            {
                var vehicle = content.Fleet[i];
                vehicle.Registration = string.Empty;
                if (string.IsNullOrWhiteSpace(vehicle.Id) || RegistrationPattern.IsMatch(vehicle.Id))
                {
                    vehicle.Id = $"car-{i + 1}";
                }
            }

            return new
            {
                logoUrl = company?.LogoUrl ?? string.Empty,
                content
            };
        });

        return Ok(payload);
    }

    /// <summary>
    /// A visitor's message from the public website (booking request, feed price question or general).
    /// Read by the owner in Admin > Portfolio > Messages.
    /// </summary>
    [HttpPost("/Portfolio/Message")]
    [IgnoreAntiforgeryToken]  // static public page without a form token; guarded by validation + per-IP limit
    [RequestSizeLimit(16_000)]
    public async Task<IActionResult> Message([FromBody] PortfolioMessageInput? input,
        [FromServices] PortfolioMessageRepository messages)
    {
        if (input is null)
        {
            return BadRequest(new { success = false, message = "Please fill in the form." });
        }

        // Hidden "website" field: people never see it, spam bots fill it. Pretend success.
        if (!string.IsNullOrEmpty(input.Website))
        {
            return Ok(new { success = true });
        }

        var topic = (input.Topic ?? "GENERAL").Trim().ToUpperInvariant();
        if (topic is not ("BOOKING" or "FEED" or "GENERAL"))
        {
            topic = "GENERAL";
        }

        var name = Clip(input.Name, 80);
        var phone = Clip(input.Phone, 20);
        var subject = Clip(input.Subject, 120);
        var pickup = Clip(input.Pickup, 150);
        var destination = Clip(input.Destination, 150);
        var text = Clip(input.Message, 1000);

        var errors = new Dictionary<string, string>();
        if (name.Length < 2) errors["name"] = "Please enter your name.";
        if (!PhonePattern.IsMatch(phone) || phone.Count(char.IsDigit) is < 10 or > 13)
            errors["phone"] = "Please enter a valid mobile number.";
        DateTime? travelDate = null;
        if (topic == "BOOKING")
        {
            if (pickup.Length < 2) errors["pickup"] = "Please enter the pickup point.";
            if (destination.Length < 2) errors["destination"] = "Please enter the destination.";
            if (DateTime.TryParseExact(input.TravelDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date) && date.Date >= DateTime.Today.AddDays(-1))
                travelDate = date.Date;
            else
                errors["travelDate"] = "Please choose the travel date.";
        }
        else if (topic == "GENERAL" && text.Length < 2)
        {
            errors["message"] = "Please write your message.";
        }

        if (errors.Count > 0)
        {
            return BadRequest(new { success = false, message = errors.Values.First(), fieldErrors = errors });
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        try
        {
            if (await messages.CountRecentFromIpAsync(ip, TimeSpan.FromHours(1)) >= MaxMessagesPerIpPerHour)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new
                {
                    success = false,
                    message = "You have already sent several messages. We will contact you soon."
                });
            }

            var company = (await _authService.GetActiveCompaniesAsync()).FirstOrDefault();
            if (company is null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { success = false, message = "Messages cannot be received right now." });
            }

            await messages.AddAsync(company.CompanyId, topic, NullIfEmpty(subject), name, phone,
                NullIfEmpty(pickup), NullIfEmpty(destination), travelDate, NullIfEmpty(text), ip);
            return Ok(new { success = true });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to save a website message");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = "Your message could not be sent. Please try again." });
        }
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private static string Clip(string? value, int max)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }
}

public sealed class PortfolioMessageInput
{
    public string? Topic { get; set; }
    public string? Subject { get; set; }
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Pickup { get; set; }
    public string? Destination { get; set; }
    public string? TravelDate { get; set; }
    public string? Message { get; set; }
    public string? Website { get; set; }
}
