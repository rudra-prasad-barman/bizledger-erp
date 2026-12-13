namespace BizLayer.AppModel;

public sealed record GstConfigurationInfo(
    string RegistrationType,
    string? Gstin,
    bool EnableGst,
    decimal EwayBillThreshold,
    bool EnableReverseCharge,
    decimal CompositionTaxRate);
