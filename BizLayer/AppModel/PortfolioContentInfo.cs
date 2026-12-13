namespace BizLayer.AppModel;

/// <summary>
/// Everything shown on the public website (/site/). Stored as JSON in
/// tbl_company_portfolio and edited from Admin > Portfolio.
/// Version 2 = car-rental design: rotating hero cars (1 main + 2 side photos each) and a fish-feed card grid.
/// </summary>
public sealed class PortfolioContentInfo
{
    public const int CurrentVersion = 2;
    public const int MaxVehicles = 12;
    public const int MaxFeeds = 24;

    public int Version { get; set; }
    public PortfolioBusinessInfo Business { get; set; } = new();
    public PortfolioHeroInfo Hero { get; set; } = new();
    public PortfolioSectionsInfo Sections { get; set; } = new();
    public List<PortfolioVehicleInfo> Fleet { get; set; } = new();
    public List<PortfolioFeedInfo> Feeds { get; set; } = new();
}

public sealed class PortfolioBusinessInfo
{
    public string Name { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string PhoneDisplay { get; set; } = string.Empty;
    public string WhatsappNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    /// <summary>How much the logo is enlarged inside its white tile (1 = as uploaded). Trims empty space round a logo.</summary>
    public decimal LogoZoom { get; set; } = 1.6m;
}

public sealed class PortfolioHeroInfo
{
    public string Title { get; set; } = string.Empty;
    public string IntroTitle { get; set; } = string.Empty;
    public string IntroText { get; set; } = string.Empty;
    public string BookButtonText { get; set; } = string.Empty;

    /// <summary>Seconds each car stays in the hero before the next one.</summary>
    public int SlideSeconds { get; set; } = 3;

    // Version 1 fields, kept so older saved content still reads.
    public string Eyebrow { get; set; } = string.Empty;
    public string TitleAccent { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Proof { get; set; } = string.Empty;
    public string VehicleImage { get; set; } = string.Empty;
    public string FeedImage { get; set; } = string.Empty;
}

public sealed class PortfolioSectionsInfo
{
    public string FleetTitle { get; set; } = string.Empty;
    public string FleetDescription { get; set; } = string.Empty;
    public string FeedTitle { get; set; } = string.Empty;
    public string FeedDescription { get; set; } = string.Empty;
    public string ContactTitle { get; set; } = string.Empty;
    public string ContactDescription { get; set; } = string.Empty;
    public string FooterDescription { get; set; } = string.Empty;

    // Version 1 fields, kept so older saved content still reads.
    public string ServicesTitle { get; set; } = string.Empty;
    public string ServicesDescription { get; set; } = string.Empty;
    public string VehicleBookingTitle { get; set; } = string.Empty;
    public string VehicleBookingDescription { get; set; } = string.Empty;
    public string FeedBookingTitle { get; set; } = string.Empty;
    public string FeedBookingDescription { get; set; } = string.Empty;
}

public sealed class PortfolioVehicleInfo
{
    public string Id { get; set; } = string.Empty;
    public string Registration { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    /// <summary>Filter chip on the website, e.g. SUV, MPV, SEDAN, PICKUP.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Short capacity shown with a seat icon, e.g. "9" or "1.29 T".</summary>
    public string Seats { get; set; } = string.Empty;

    /// <summary>Big hero photo and fleet-card photo.</summary>
    public string Image { get; set; } = string.Empty;

    /// <summary>Up to two smaller hero photos of the same car; empty entries are skipped.</summary>
    public List<string> SideImages { get; set; } = new();

    public string Type { get; set; } = string.Empty;
    public string UseCase { get; set; } = string.Empty;
    public string CapacityNote { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
}

public sealed class PortfolioFeedInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string PackSize { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PriceText { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
}
