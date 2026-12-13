namespace BizLayer.AppModel;

/// <summary>
/// Built-in content for the public business website (/site/), used until the owner edits it in Admin > Portfolio.
/// The business and products here are fictional demo content. No phone or WhatsApp number is published by default:
/// visitors send an enquiry, which the owner reads in Admin > Portfolio > Messages.
/// </summary>
public static class PortfolioContentDefaults
{
    public const string VehicleFolder = "/site/public/images/vehicles/";
    public const string FeedFolder = "/site/public/images/feed/";

    public static PortfolioContentInfo Create() => new()
    {
        Version = PortfolioContentInfo.CurrentVersion,
        Business = CreateBusiness(),
        Hero = CreateHero(),
        Sections = CreateSections(),
        Fleet = CreateFleet(),
        Feeds = CreateFeeds()
    };

    public static PortfolioBusinessInfo CreateBusiness() => new()
    {
        Name = "Sunrise Travels & Agro",
        Domain = string.Empty,
        OwnerName = "Sunrise Travels & Agro",
        PhoneDisplay = string.Empty,
        WhatsappNumber = string.Empty,
        Address = "14, Station Road, Market Area",
        LogoZoom = 1.2m
    };

    public static PortfolioHeroInfo CreateHero() => new()
    {
        Title = "Reliable rides. Healthy ponds.",
        IntroTitle = "Vehicles on hire, feed on time",
        IntroText = "Family trips, station pickups or goods to move? Pick a vehicle and send us the place and date. " +
                    "We will call you back with availability and price.",
        BookButtonText = "Book a vehicle",
        SlideSeconds = 4
    };

    public static PortfolioSectionsInfo CreateSections() => new()
    {
        FleetTitle = "A fleet for every journey",
        FleetDescription = "SUVs, MPVs, sedans and pickups. Every vehicle is serviced on schedule and cleaned before each trip.",
        FeedTitle = "Fish feed for healthy ponds",
        FeedDescription = "We also supply floating fish feed for ponds, biofloc and cage farms. Send a message for today's stock and price.",
        ContactTitle = "Tell us where you are going.",
        ContactDescription = "Send your pickup point, destination and travel date, or the feed you need. We will call you back.",
        FooterDescription = "Vehicle hire, goods transport and fish-feed supply. (Fictional demo business for BizLedger ERP.)"
    };

    public static List<PortfolioVehicleInfo> CreateFleet() => new()
    {
        Vehicle("suv-9", "9-SEATER SUV", "SUV", "9", "suv.svg", "Passenger & field travel", "Comfortable group travel",
            "Spacious 9-seater for family trips and field visits", "Passenger", "Field visits"),
        Vehicle("pickup-1t", "1.3 T PICKUP", "PICKUP", "2", "pickup.svg", "Pickup & cargo", "Goods and feed transport",
            "1.3-tonne pickup for shop goods and feed bags", "Pickup", "Goods transport"),
        Vehicle("mpv-7", "7-SEATER MPV", "MPV", "7", "mpv.svg", "Passenger & business travel", "Business and family journeys",
            "Comfortable 7-seater for family and business travel", "Passenger", "Business"),
        Vehicle("sedan-5", "COMPACT SEDAN", "SEDAN", "5", "sedan.svg", "Compact travel", "Local trips and station pickups",
            "Compact sedan for local trips and customer visits", "Compact", "Local trips"),
    };

    public static List<PortfolioFeedInfo> CreateFeeds() => new()
    {
        Feed("grower-4mm", "AquaGrow Floating Feed", "Floating · 4 mm", "40 kg bag", "Floating grower feed for pond, biofloc and cage culture.", "feed-green.svg"),
        Feed("starter-08", "FingerStart Starter Feed", "Floating · 0.8 mm", "10 kg bag", "Small floating pellets for fingerlings and young fish.", "feed-blue.svg"),
        Feed("pondpro-35", "PondPro Daily", "Floating · 3 mm", "35 kg bag", "Everyday floating feed for steady, healthy growth.", "feed-orange.svg"),
        Feed("carpmax-50", "CarpMax Sinking Feed", "Sinking · 2 mm", "50 kg bag", "Sinking pellets for carp and other bottom feeders.", "feed-purple.svg"),
    };

    private static PortfolioVehicleInfo Vehicle(string id, string model, string category, string seats, string image,
        string type, string useCase, string capacity, params string[] tags) => new()
    {
        Id = id,
        Registration = string.Empty,
        Model = model,
        Category = category,
        Seats = seats,
        Image = VehicleFolder + image,
        SideImages = new(),
        Type = type,
        UseCase = useCase,
        CapacityNote = capacity,
        Tags = tags.ToList()
    };

    private static PortfolioFeedInfo Feed(string id, string name, string tag, string pack, string description, string image) => new()
    {
        Id = id,
        Name = name,
        Tag = tag,
        PackSize = pack,
        Description = description,
        PriceText = "Ask for today's price",
        Image = FeedFolder + image
    };
}
