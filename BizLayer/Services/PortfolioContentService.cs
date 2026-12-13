using System.Text.Json;
using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class PortfolioContentService : IPortfolioContentService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // Images shipped with the website; anything else must be an upload under /client/{companyId}/portfolio/.
    private static readonly string[] BuiltInImageFolders =
    {
        "/site/assets/",
        PortfolioContentDefaults.VehicleFolder,
        PortfolioContentDefaults.FeedFolder
    };

    private readonly PortfolioContentRepository _repository;

    public PortfolioContentService(PortfolioContentRepository repository)
    {
        _repository = repository;
    }

    public async Task<PortfolioContentInfo> GetAsync(int companyId)
    {
        if (companyId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(companyId));
        }

        var storedJson = await _repository.GetAsync(companyId);
        if (storedJson is null)
        {
            return PortfolioContentDefaults.Create();
        }

        var content = JsonSerializer.Deserialize<PortfolioContentInfo>(storedJson, JsonOptions)
            ?? throw new InvalidDataException("Saved portfolio settings are not valid JSON content.");
        return Normalize(content);
    }

    public async Task SaveAsync(int companyId, int userId, PortfolioContentInfo content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (companyId <= 0 || userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(companyId));
        }

        if (content.Business is null || content.Hero is null || content.Sections is null ||
            content.Fleet is null || content.Feeds is null)
        {
            throw new ArgumentException("Portfolio settings are incomplete.");
        }

        if (content.Fleet.Count is < 1 or > PortfolioContentInfo.MaxVehicles)
        {
            throw new ArgumentException(
                $"Add between 1 and {PortfolioContentInfo.MaxVehicles} vehicles.");
        }

        if (content.Feeds.Count > PortfolioContentInfo.MaxFeeds)
        {
            throw new ArgumentException(
                $"Add at most {PortfolioContentInfo.MaxFeeds} fish-feed cards.");
        }

        if (content.Fleet.Any(vehicle => vehicle is null ||
                                         string.IsNullOrWhiteSpace(vehicle.Id) ||
                                         string.IsNullOrWhiteSpace(vehicle.Model) ||
                                         string.IsNullOrWhiteSpace(vehicle.Image) ||
                                         vehicle.Tags is null || vehicle.SideImages is null ||
                                         vehicle.SideImages.Count > 2))
        {
            throw new ArgumentException("Every vehicle needs a model name and a main photo.");
        }

        if (content.Feeds.Any(feed => feed is null || string.IsNullOrWhiteSpace(feed.Id) ||
                                      string.IsNullOrWhiteSpace(feed.Name)))
        {
            throw new ArgumentException("Every fish-feed card needs a name.");
        }

        var ids = content.Fleet.Select(vehicle => vehicle.Id).Concat(content.Feeds.Select(feed => feed.Id)).ToList();
        if (ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count)
        {
            throw new ArgumentException("Two vehicles or feed cards have the same id. Reload the page and try again.");
        }

        if (!IsWhatsAppNumber(content.Business.WhatsappNumber))
        {
            throw new ArgumentException("WhatsApp number must contain 10 to 15 digits.");
        }

        if (content.Business.LogoZoom is < 1m or > 3m)
        {
            throw new ArgumentException("Logo zoom must be between 1 and 3.");
        }

        if (content.Hero.SlideSeconds is < 2 or > 30)
        {
            throw new ArgumentException("Seconds per car must be between 2 and 30.");
        }

        var requiredImages = content.Fleet.Select(vehicle => vehicle.Image);
        var optionalImages = content.Fleet.SelectMany(vehicle => vehicle.SideImages)
            .Concat(content.Feeds.Select(feed => feed.Image))
            .Where(path => !string.IsNullOrEmpty(path));
        if (requiredImages.Concat(optionalImages).Any(path => !IsAllowedImagePath(companyId, path)))
        {
            throw new ArgumentException("An image path is invalid. Upload an image using this page.");
        }

        content.Version = PortfolioContentInfo.CurrentVersion;
        await _repository.SaveAsync(
            companyId,
            userId,
            JsonSerializer.Serialize(content, JsonOptions));
    }

    /// <summary>
    /// Brings content saved by the first (fish-feed focused) website up to the car-rental design:
    /// new headings, side photos for the built-in cars and the default feed cards. Business details and
    /// each vehicle's own details are kept. Nothing is written until the owner saves the page.
    /// </summary>
    public static PortfolioContentInfo Normalize(PortfolioContentInfo content)
    {
        content.Business ??= PortfolioContentDefaults.CreateBusiness();
        content.Hero ??= PortfolioContentDefaults.CreateHero();
        content.Sections ??= PortfolioContentDefaults.CreateSections();
        content.Fleet ??= new List<PortfolioVehicleInfo>();
        content.Fleet.RemoveAll(vehicle => vehicle is null);
        content.Feeds ??= new List<PortfolioFeedInfo>();
        content.Feeds.RemoveAll(feed => feed is null);
        foreach (var vehicle in content.Fleet)
        {
            vehicle.SideImages ??= new List<string>();
            vehicle.Tags ??= new List<string>();
        }

        if (content.Version < 2)
        {
            var hero = PortfolioContentDefaults.CreateHero();
            content.Hero.Title = hero.Title;
            content.Hero.IntroTitle = hero.IntroTitle;
            content.Hero.IntroText = hero.IntroText;
            content.Hero.BookButtonText = hero.BookButtonText;
            content.Hero.SlideSeconds = hero.SlideSeconds;

            var sections = PortfolioContentDefaults.CreateSections();
            content.Sections.FleetTitle = sections.FleetTitle;
            content.Sections.FleetDescription = sections.FleetDescription;
            content.Sections.FeedTitle = sections.FeedTitle;
            content.Sections.FeedDescription = sections.FeedDescription;
            content.Sections.ContactTitle = sections.ContactTitle;
            content.Sections.ContactDescription = sections.ContactDescription;
            content.Sections.FooterDescription = sections.FooterDescription;
            content.Business.LogoZoom = PortfolioContentDefaults.CreateBusiness().LogoZoom;

            var builtIn = PortfolioContentDefaults.CreateFleet();
            foreach (var vehicle in content.Fleet)
            {
                var match = builtIn.FirstOrDefault(item => string.Equals(item.Id, vehicle.Id, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(vehicle.Category)) vehicle.Category = match.Category;
                if (string.IsNullOrWhiteSpace(vehicle.Seats)) vehicle.Seats = match.Seats;
                vehicle.CapacityNote = match.CapacityNote;
                // A vehicle still on its built-in photo gets the new built-in main and side photos.
                if (vehicle.Image.StartsWith(PortfolioContentDefaults.VehicleFolder, StringComparison.Ordinal))
                {
                    vehicle.Image = match.Image;
                    if (vehicle.SideImages.Count == 0) vehicle.SideImages = match.SideImages;
                }
            }

            if (content.Feeds.Count == 0)
            {
                content.Feeds = PortfolioContentDefaults.CreateFeeds();
            }

            content.Version = PortfolioContentInfo.CurrentVersion;
        }

        if (content.Business.LogoZoom is < 1m or > 3m) content.Business.LogoZoom = 1.6m;
        if (content.Hero.SlideSeconds is < 2 or > 30) content.Hero.SlideSeconds = 3;
        return content;
    }

    private static bool IsWhatsAppNumber(string? value) =>
        value is { Length: >= 10 and <= 15 } && value.All(char.IsDigit);

    public static bool IsAllowedImagePath(int companyId, string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        var prefix = BuiltInImageFolders.FirstOrDefault(folder => path.StartsWith(folder, StringComparison.Ordinal))
                     ?? $"/client/{companyId}/portfolio/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var fileName = path[prefix.Length..];
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return !string.IsNullOrWhiteSpace(fileName) &&
               Path.GetFileName(fileName) == fileName &&
               fileName.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.') &&
               extension is ".png" or ".jpg" or ".jpeg" or ".webp";
    }
}
