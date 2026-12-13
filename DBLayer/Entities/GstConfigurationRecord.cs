namespace DBLayer.Entities;

public sealed record GstConfigurationRecord(
    string RegistrationType,
    string? Gstin,
    bool EnableGst,
    decimal EwayBillThreshold,
    bool EnableReverseCharge,
    decimal CompositionTaxRate);
