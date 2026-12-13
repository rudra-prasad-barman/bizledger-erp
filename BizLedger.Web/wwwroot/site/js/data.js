// Built-in content, used only if /Portfolio/Content cannot be reached.
// The real content is edited in BizLedger: Admin > Portfolio (defaults in BizLayer/AppModel/PortfolioContentDefaults.cs).
// "Sunrise Travels & Agro" is a fictional demo business. No phone or WhatsApp number is published by default:
// visitors send a message instead, which the owner reads in Admin > Portfolio > Messages.
(function () {
  var car = "/site/public/images/vehicles/";
  var feed = "/site/public/images/feed/";
  window.SiteData = {
    business: { name: "Sunrise Travels & Agro", address: "14, Station Road, Market Area", logoZoom: 1.2 },
    hero: {
      title: "Reliable rides. Healthy ponds.",
      introText: "Family trips, station pickups or goods to move? Pick a vehicle and send us the place and date. We will call you back with availability and price.",
      bookButtonText: "Book a vehicle",
      slideSeconds: 4
    },
    sections: {
      fleetTitle: "A fleet for every journey",
      fleetDescription: "SUVs, MPVs, sedans and pickups. Every vehicle is serviced on schedule and cleaned before each trip.",
      feedTitle: "Fish feed for healthy ponds",
      feedDescription: "We also supply floating fish feed for ponds, biofloc and cage farms. Send a message for today's stock and price.",
      contactTitle: "Tell us where you are going.",
      contactDescription: "Send your pickup point, destination and travel date, or the feed you need. We will call you back.",
      footerDescription: "Vehicle hire, goods transport and fish-feed supply. (Fictional demo business for BizLedger ERP.)"
    },
    // Fixed texts of the Heritage design (not edited in Admin)
    services: [
      { icon: "bi-heart", title: "Weddings & functions", text: "Clean, decoration-ready vehicles for the family and guests." },
      { icon: "bi-people", title: "Family trips", text: "Roomy 7 and 9-seaters for long drives with the whole family." },
      { icon: "bi-briefcase", title: "Business travel", text: "On-time pickups for meetings, site visits and office runs." },
      { icon: "bi-train-front", title: "Station & airport", text: "Drop and pickup at the station or airport, any hour." },
      { icon: "bi-truck", title: "Goods transport", text: "Pickup truck for shop goods, farm supplies and feed bags." },
      { icon: "bi-geo-alt", title: "Local & outstation", text: "Short town trips or long outstation journeys, your choice." }
    ],
    steps: [
      { title: "Pick a vehicle", text: "Choose the vehicle that fits your trip and group size." },
      { title: "Send your request", text: "Share pickup point, destination and travel date here." },
      { title: "Get a call back", text: "We call you with availability and the price." }
    ],
    fleet: [
      { id: "suv-9", model: "9-SEATER SUV", category: "SUV", seats: "9", image: car + "suv.svg", sideImages: [],
        type: "Passenger & field travel", capacityNote: "Spacious 9-seater for family trips and field visits", tags: ["Passenger", "Field visits"] },
      { id: "pickup-1t", model: "1.3 T PICKUP", category: "PICKUP", seats: "2", image: car + "pickup.svg", sideImages: [],
        type: "Pickup & cargo", capacityNote: "1.3-tonne pickup for shop goods and feed bags", tags: ["Pickup", "Goods transport"] },
      { id: "mpv-7", model: "7-SEATER MPV", category: "MPV", seats: "7", image: car + "mpv.svg", sideImages: [],
        type: "Passenger & business travel", capacityNote: "Comfortable 7-seater for family and business travel", tags: ["Passenger", "Business"] },
      { id: "sedan-5", model: "COMPACT SEDAN", category: "SEDAN", seats: "5", image: car + "sedan.svg", sideImages: [],
        type: "Compact travel", capacityNote: "Compact sedan for local trips and customer visits", tags: ["Compact", "Local trips"] }
    ],
    feeds: [
      { id: "grower-4mm", name: "AquaGrow Floating Feed", tag: "Floating · 4 mm", packSize: "40 kg bag",
        description: "Floating grower feed for pond, biofloc and cage culture.", image: feed + "feed-green.svg" },
      { id: "starter-08", name: "FingerStart Starter Feed", tag: "Floating · 0.8 mm", packSize: "10 kg bag",
        description: "Small floating pellets for fingerlings and young fish.", image: feed + "feed-blue.svg" },
      { id: "pondpro-35", name: "PondPro Daily", tag: "Floating · 3 mm", packSize: "35 kg bag",
        description: "Everyday floating feed for steady, healthy growth.", image: feed + "feed-orange.svg" },
      { id: "carpmax-50", name: "CarpMax Sinking Feed", tag: "Sinking · 2 mm", packSize: "50 kg bag",
        description: "Sinking pellets for carp and other bottom feeders.", image: feed + "feed-purple.svg" }
    ]
  };
})();
