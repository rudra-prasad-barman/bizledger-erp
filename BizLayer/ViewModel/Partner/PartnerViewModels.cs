using BizLayer.AppModel;

namespace BizLayer.ViewModel.Partner;

public sealed class PartnerIndexViewModel
{
    public IReadOnlyList<PartnerInfo> Partners { get; init; } = [];
}

public sealed class PartnerInvestmentViewModel
{
    public IReadOnlyList<PartnerOptionInfo> Partners { get; init; } = [];
    public IReadOnlyList<PartnerBankOptionInfo> Banks { get; init; } = [];
    public IReadOnlyList<PartnerPaymentOptionInfo> PaymentModes { get; init; } = [];
    public IReadOnlyList<PartnerInvestmentInfo> Investments { get; init; } = [];
}
