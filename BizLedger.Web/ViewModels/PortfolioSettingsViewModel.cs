using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BizLayer.AppModel;
using Microsoft.AspNetCore.Http;

namespace BizLedger.Web.ViewModels;

public sealed class PortfolioSettingsViewModel
{
    public PortfolioBusinessSettingsViewModel Business { get; set; } = new();
    public PortfolioHeroSettingsViewModel Hero { get; set; } = new();
    public PortfolioSectionsSettingsViewModel Sections { get; set; } = new();
    public List<PortfolioVehicleSettingsViewModel> Fleet { get; set; } = new();
    public List<PortfolioFeedSettingsViewModel> Feeds { get; set; } = new();

    /// <summary>Company logo from the company profile (shown on the website header).</summary>
    public string LogoUrl { get; set; } = "/img/default-logo.png";

    public static PortfolioSettingsViewModel From(PortfolioContentInfo content) => new()
    {
        Business = new PortfolioBusinessSettingsViewModel
        {
            Name = content.Business.Name,
            Domain = content.Business.Domain,
            OwnerName = content.Business.OwnerName,
            PhoneDisplay = content.Business.PhoneDisplay,
            WhatsappNumber = content.Business.WhatsappNumber,
            Address = content.Business.Address,
            LogoZoom = content.Business.LogoZoom
        },
        Hero = new PortfolioHeroSettingsViewModel
        {
            Title = content.Hero.Title,
            IntroTitle = content.Hero.IntroTitle,
            IntroText = content.Hero.IntroText,
            BookButtonText = content.Hero.BookButtonText,
            SlideSeconds = content.Hero.SlideSeconds
        },
        Sections = new PortfolioSectionsSettingsViewModel
        {
            FleetTitle = content.Sections.FleetTitle,
            FleetDescription = content.Sections.FleetDescription,
            FeedTitle = content.Sections.FeedTitle,
            FeedDescription = content.Sections.FeedDescription,
            ContactTitle = content.Sections.ContactTitle,
            ContactDescription = content.Sections.ContactDescription,
            FooterDescription = content.Sections.FooterDescription
        },
        Fleet = content.Fleet.Select(vehicle => new PortfolioVehicleSettingsViewModel
        {
            Id = vehicle.Id,
            Registration = vehicle.Registration,
            Model = vehicle.Model,
            Category = vehicle.Category,
            Seats = vehicle.Seats,
            Type = vehicle.Type,
            CapacityNote = vehicle.CapacityNote,
            Tags = string.Join(", ", vehicle.Tags),
            Image = vehicle.Image,
            SideImage1 = vehicle.SideImages.ElementAtOrDefault(0) ?? string.Empty,
            SideImage2 = vehicle.SideImages.ElementAtOrDefault(1) ?? string.Empty
        }).ToList(),
        Feeds = content.Feeds.Select(feed => new PortfolioFeedSettingsViewModel
        {
            Id = feed.Id,
            Name = feed.Name,
            Tag = feed.Tag,
            PackSize = feed.PackSize,
            Description = feed.Description,
            PriceText = feed.PriceText,
            Image = feed.Image
        }).ToList()
    };

    /// <summary>Builds the content to save; fields this page does not edit are kept from <paramref name="current"/>.</summary>
    public PortfolioContentInfo ToContent(PortfolioContentInfo current)
    {
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return new PortfolioContentInfo
        {
            Version = PortfolioContentInfo.CurrentVersion,
            Business = new PortfolioBusinessInfo
            {
                Name = Clean(Business.Name),
                Domain = Clean(Business.Domain),
                OwnerName = Clean(Business.OwnerName),
                PhoneDisplay = Clean(Business.PhoneDisplay),
                WhatsappNumber = Clean(Business.WhatsappNumber),
                Address = Clean(Business.Address),
                LogoZoom = Math.Round(Business.LogoZoom, 2)
            },
            Hero = new PortfolioHeroInfo
            {
                Title = Clean(Hero.Title),
                IntroTitle = Clean(Hero.IntroTitle),
                IntroText = Clean(Hero.IntroText),
                BookButtonText = Clean(Hero.BookButtonText),
                SlideSeconds = Hero.SlideSeconds,
                Eyebrow = current.Hero.Eyebrow,
                TitleAccent = current.Hero.TitleAccent,
                Subtitle = current.Hero.Subtitle,
                Proof = current.Hero.Proof,
                VehicleImage = current.Hero.VehicleImage,
                FeedImage = current.Hero.FeedImage
            },
            Sections = new PortfolioSectionsInfo
            {
                FleetTitle = Clean(Sections.FleetTitle),
                FleetDescription = Clean(Sections.FleetDescription),
                FeedTitle = Clean(Sections.FeedTitle),
                FeedDescription = Clean(Sections.FeedDescription),
                ContactTitle = Clean(Sections.ContactTitle),
                ContactDescription = Clean(Sections.ContactDescription),
                FooterDescription = Clean(Sections.FooterDescription),
                ServicesTitle = current.Sections.ServicesTitle,
                ServicesDescription = current.Sections.ServicesDescription,
                VehicleBookingTitle = current.Sections.VehicleBookingTitle,
                VehicleBookingDescription = current.Sections.VehicleBookingDescription,
                FeedBookingTitle = current.Sections.FeedBookingTitle,
                FeedBookingDescription = current.Sections.FeedBookingDescription
            },
            Fleet = Fleet.Select(vehicle =>
            {
                var id = UniqueId(vehicle.Id, "car", usedIds);
                var previous = current.Fleet.FirstOrDefault(item => item.Id == id);
                return new PortfolioVehicleInfo
                {
                    Id = id,
                    Registration = Clean(vehicle.Registration).ToUpperInvariant(),
                    Model = Clean(vehicle.Model),
                    Category = Clean(vehicle.Category).ToUpperInvariant(),
                    Seats = Clean(vehicle.Seats),
                    Image = vehicle.Image ?? string.Empty,
                    SideImages = new List<string> { vehicle.SideImage1 ?? string.Empty, vehicle.SideImage2 ?? string.Empty },
                    Type = Clean(vehicle.Type),
                    UseCase = previous?.UseCase ?? string.Empty,
                    CapacityNote = Clean(vehicle.CapacityNote),
                    Tags = (vehicle.Tags ?? string.Empty)
                        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .ToList()
                };
            }).ToList(),
            Feeds = Feeds.Select(feed => new PortfolioFeedInfo
            {
                Id = UniqueId(feed.Id, "feed", usedIds),
                Name = Clean(feed.Name),
                Tag = Clean(feed.Tag),
                PackSize = Clean(feed.PackSize),
                Description = Clean(feed.Description),
                PriceText = Clean(feed.PriceText),
                Image = feed.Image ?? string.Empty
            }).ToList()
        };
    }

    private static string Clean(string? value) => (value ?? string.Empty).Trim();

    // Keeps an existing id; a new row (or a tampered id) gets a fresh one.
    private static string UniqueId(string? id, string prefix, ISet<string> usedIds)
    {
        var candidate = (id ?? string.Empty).Trim();
        if (candidate.Length is 0 or > 40 ||
            !candidate.All(character => char.IsAsciiLetterOrDigit(character) || character == '-') ||
            usedIds.Contains(candidate))
        {
            candidate = $"{prefix}-{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..10]}";
        }

        usedIds.Add(candidate);
        return candidate;
    }
}

public sealed class PortfolioBusinessSettingsViewModel
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(120), RegularExpression(@"^[A-Za-z0-9.-]+$", ErrorMessage = "Website domain can contain only letters, numbers, dots and dashes.")]
    public string? Domain { get; set; }

    [Required, StringLength(100)]
    public string OwnerName { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string PhoneDisplay { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{10,15}$", ErrorMessage = "WhatsApp number must contain 10 to 15 digits.")]
    public string WhatsappNumber { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Address { get; set; }

    [Range(typeof(decimal), "1", "3", ErrorMessage = "Logo zoom must be between 1 and 3.")]
    public decimal LogoZoom { get; set; } = 1.6m;
}

public sealed class PortfolioHeroSettingsViewModel
{
    [Required, StringLength(80)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string IntroTitle { get; set; } = string.Empty;

    [Required, StringLength(400)]
    public string IntroText { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string BookButtonText { get; set; } = string.Empty;

    [Range(2, 30, ErrorMessage = "Seconds per car must be between 2 and 30.")]
    public int SlideSeconds { get; set; } = 3;
}

public sealed class PortfolioSectionsSettingsViewModel
{
    [Required, StringLength(80)]
    public string FleetTitle { get; set; } = string.Empty;

    [Required, StringLength(400)]
    public string FleetDescription { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string FeedTitle { get; set; } = string.Empty;

    [Required, StringLength(400)]
    public string FeedDescription { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string ContactTitle { get; set; } = string.Empty;

    [Required, StringLength(400)]
    public string ContactDescription { get; set; } = string.Empty;

    [Required, StringLength(400)]
    public string FooterDescription { get; set; } = string.Empty;
}

public sealed class PortfolioVehicleSettingsViewModel
{
    [StringLength(40)]
    public string? Id { get; set; }

    [StringLength(20)]
    public string? Registration { get; set; }

    [Required(ErrorMessage = "Every vehicle needs a model name."), StringLength(80)]
    public string Model { get; set; } = string.Empty;

    [Required(ErrorMessage = "Every vehicle needs a category (for example SUV)."), StringLength(20)]
    public string Category { get; set; } = string.Empty;

    [StringLength(12)]
    public string? Seats { get; set; }

    [StringLength(80)]
    public string? Type { get; set; }

    [StringLength(200)]
    public string? CapacityNote { get; set; }

    [StringLength(200)]
    public string? Tags { get; set; }

    [StringLength(400)]
    public string? Image { get; set; }

    [StringLength(400)]
    public string? SideImage1 { get; set; }

    [StringLength(400)]
    public string? SideImage2 { get; set; }

    public IFormFile? ImageFile { get; set; }
    public IFormFile? SideImage1File { get; set; }
    public IFormFile? SideImage2File { get; set; }
}

public sealed class PortfolioFeedSettingsViewModel
{
    [StringLength(40)]
    public string? Id { get; set; }

    [Required(ErrorMessage = "Every fish-feed card needs a name."), StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [StringLength(60)]
    public string? Tag { get; set; }

    [StringLength(40)]
    public string? PackSize { get; set; }

    [StringLength(300)]
    public string? Description { get; set; }

    [StringLength(60)]
    public string? PriceText { get; set; }

    [StringLength(400)]
    public string? Image { get; set; }

    public IFormFile? ImageFile { get; set; }
}
