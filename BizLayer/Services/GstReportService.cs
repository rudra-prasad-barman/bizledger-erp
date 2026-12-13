using BizLayer.AppModel;
using BizLayer.Interfaces;
using DBLayer.Entities;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class GstReportService : IGstReportService
{
    private readonly GstReportRepository _repository;

    public GstReportService(GstReportRepository repository)
    {
        _repository = repository;
    }

    public async Task<Gstr1ReportInfo> GetGstr1Async(int companyId, DateTime from, DateTime to)
    {
        ValidateRange(companyId, from, to);
        var b2b = await _repository.GetSalesAsync(companyId, from, to, b2b: true);
        var b2c = await _repository.GetSalesAsync(companyId, from, to, b2b: false);
        var hsn = await _repository.GetSalesHsnAsync(companyId, from, to);
        var supplies = await _repository.GetSupplyBreakdownAsync(companyId, from, to, "SALE");
        return new Gstr1ReportInfo(b2b.Select(ToInfo).ToArray(),
            b2c.Select(ToInfo).ToArray(), hsn.Select(ToInfo).ToArray())
        {
            SupplyBreakdown = supplies.Select(ToInfo).ToArray()
        };
    }

    public async Task<Gstr2ReportInfo> GetGstr2Async(int companyId, DateTime from, DateTime to)
    {
        ValidateRange(companyId, from, to);
        var purchases = await _repository.GetPurchasesAsync(companyId, from, to);
        var supplies = await _repository.GetSupplyBreakdownAsync(companyId, from, to, "PURCHASE");
        return new Gstr2ReportInfo(purchases.Select(ToInfo).ToArray())
        {
            SupplyBreakdown = supplies.Select(ToInfo).ToArray()
        };
    }

    public async Task<Gstr3BReportInfo> GetGstr3BAsync(int companyId, DateTime from, DateTime to)
    {
        ValidateRange(companyId, from, to);
        var summary = await _repository.GetSummaryAsync(companyId, from, to);
        var outwardSupplies = await _repository.GetSupplyBreakdownAsync(companyId, from, to, "SALE");
        var inputSupplies = await _repository.GetSupplyBreakdownAsync(companyId, from, to, "PURCHASE");
        return new Gstr3BReportInfo(
            summary.OutwardTaxable, summary.OutwardCgst, summary.OutwardSgst, summary.OutwardIgst,
            summary.InputTaxable, summary.InputCgst, summary.InputSgst, summary.InputIgst)
        {
            OutwardSupplies = outwardSupplies.Select(ToInfo).ToArray(),
            InputSupplies = inputSupplies.Select(ToInfo).ToArray()
        };
    }

    private static void ValidateRange(int companyId, DateTime from, DateTime to)
    {
        if (companyId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(companyId));
        }
        if (from.Date > to.Date)
        {
            throw new ArgumentException("The report start date cannot be after its end date.");
        }
    }

    private static GstInvoiceInfo ToInfo(GstInvoiceRecord row) =>
        new(row.VoucherNumber, row.VoucherDate, row.PartyName, row.Gstin, row.PlaceOfSupply,
            row.VoucherType, row.Taxable, row.Cgst, row.Sgst, row.Igst, row.Total);

    private static GstHsnInfo ToInfo(GstHsnRecord row) =>
        new(row.GstNature, row.HsnCode, row.ItemName, row.Unit, row.Quantity,
            row.Taxable, row.Cgst, row.Sgst, row.Igst);

    private static GstSupplyInfo ToInfo(GstSupplyRecord row) =>
        new(row.GstNature, row.TaxableValue, row.Cgst, row.Sgst, row.Igst);
}
