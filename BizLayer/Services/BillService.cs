using System.Text.Json;
using System.Globalization;
using BizLayer.AppModel;
using BizLayer.Helpers;
using BizLayer.Interfaces;
using DBLayer.Repositories;

namespace BizLayer.Services;

public sealed class BillService : IBillService
{
    private readonly BillRepository _repository;

    public BillService(BillRepository repository)
    {
        _repository = repository;
    }

    public async Task<(IReadOnlyList<BillListRow> Rows, int Total, int Filtered)> SearchAsync(
        int companyId, string billType, string? search, int start, int length, string? bcode)
    {
        EnsureBillType(billType);
        var result = await _repository.SearchAsync(companyId, billType, search, start, length, bcode);
        return (result.Rows.Select(x => new BillListRow(
            x.Id, x.Number, x.Date, x.PartyName, x.Status, x.Taxable,
            x.Cgst, x.Sgst, x.Igst, x.Total)).ToArray(), result.Total, result.Filtered);
    }

    public async Task<IReadOnlyList<BillPartyOption>> PartiesAsync(int companyId, string billType)
    {
        EnsureBillType(billType);
        var parties = await _repository.GetPartiesAsync(companyId, billType);
        return parties.Select(x => new BillPartyOption(x.Id, x.Name, x.StateCode, x.ShippingAddress)).ToArray();
    }

    public async Task<IReadOnlyList<BillItemOption>> ItemsAsync(
        int companyId, string? bcode, bool includeInactive = false)
    {
        var items = await _repository.GetItemsAsync(companyId, bcode, includeInactive);
        return items.Select(x => new BillItemOption(
            x.Id, x.Name, x.Unit, x.SecondaryUnit, x.ConversionFactor,
            x.SaleRate, x.PurchaseRate, x.Stock,
            x.CgstRate, x.SgstRate, x.IgstRate, x.SaleRateUnit, x.PurchaseRateUnit,
            x.PrimaryUnitId, x.SecondaryUnitId, x.PrimaryBaseQuantity,
            x.SecondaryBaseQuantity, x.SaleRateUnitBaseQuantity, x.PurchaseRateUnitBaseQuantity)).ToArray();
    }

    public async Task<BillFormOptions> FormOptionsAsync(int companyId, string? bcode)
    {
        var options = await _repository.GetFormOptionsAsync(companyId, bcode);
        return new BillFormOptions(
            options.PaymentModes.Select(x => new BillLookupOption(x.Id, x.Name, false, x.Kind)).ToArray(),
            options.Banks.Select(x => new BillLookupOption(x.Id, x.Name, x.IsDefault)).ToArray(),
            options.Vehicles.Select(x => new BillLookupOption(x.Id, x.Name)).ToArray(),
            options.CompanyStateCode,
            options.CompanyGstin,
            options.CompanyAddress);
    }

    public async Task<IReadOnlyList<BillReturnSource>> ReturnSourcesAsync(
        int companyId, string returnType, int partyId, string bCode)
    {
        EnsureBillType(returnType);
        if (returnType is not ("SALE_RETURN" or "PURCHASE_RETURN") || partyId <= 0 ||
            string.IsNullOrWhiteSpace(bCode))
        {
            throw new ArgumentException("Choose a return type, branch, and party.");
        }

        return (await _repository.GetReturnSourcesAsync(companyId, returnType, partyId, bCode))
            .Select(row => new BillReturnSource(
                row.VoucherId, row.VoucherNumber, row.VoucherDate, row.PartyName,
                row.Total, row.BalanceDue, row.IsInterstate)).ToArray();
    }

    public async Task<IReadOnlyList<BillReturnLine>> ReturnLinesAsync(
        int companyId, string returnType, int partyId, long originalVoucherId, string bCode)
    {
        EnsureBillType(returnType);
        if (returnType is not ("SALE_RETURN" or "PURCHASE_RETURN") || partyId <= 0 ||
            originalVoucherId <= 0 ||
            string.IsNullOrWhiteSpace(bCode))
        {
            throw new ArgumentException("Choose a return type, branch, party, and original bill.");
        }

        return (await _repository.GetReturnLinesAsync(
                companyId, returnType, partyId, originalVoucherId, bCode))
            .Select(row => new BillReturnLine(
                row.ItemId, row.ItemName, row.RemainingQuantity, row.OriginalQuantity,
                row.Rate, row.DiscountAmount, row.CgstRate, row.SgstRate, row.IgstRate,
                row.PrimaryBaseQuantity)).ToArray();
    }

    public async Task<BizLayer.AppModel.BillPostResult> PostAsync(int companyId, int userId, BillDraft draft)
    {
        EnsureBillType(draft.BillType);
        if (draft.PartyId <= 0)
        {
            throw new ArgumentException("Select a party.");
        }

        if (draft.Lines.Count == 0)
        {
            throw new ArgumentException("Add at least one item.");
        }

        foreach (var line in draft.Lines)
        {
            if (line.ItemId <= 0 || line.Quantity <= 0 || line.Quantity != decimal.Round(line.Quantity, 3) || line.Rate < 0 ||
                line.SecondaryQuantity < 0 || line.DiscountAmount < 0)
            {
                throw new ArgumentException("Each item needs a valid item, quantity (up to 3 decimal places), rate and discount.");
            }
        }

        foreach (var split in draft.PaymentSplits ?? Array.Empty<BillPaymentSplitDraft>())
        {
            if (split.PaymentModeId <= 0 || split.Amount <= 0 || split.Amount != decimal.Round(split.Amount, 2) ||
                split.ReferenceNo?.Length > 80)
            {
                throw new ArgumentException("Each payment split needs an active mode and a positive amount up to two decimal places.");
            }

            if (!await _repository.IsActivePaymentModeAsync(companyId, split.PaymentModeId))
            {
                throw new ArgumentException("Select an active payment mode for each payment split.");
            }

            if (split.BankAccountId is int splitBankId &&
                !await _repository.IsActiveBankAsync(companyId, splitBankId))
            {
                throw new ArgumentException("Select an active bank account for each payment split.");
            }
        }

        if (draft.PaymentModeId is int paymentModeId &&
            !await _repository.IsActivePaymentModeAsync(companyId, paymentModeId))
        {
            throw new ArgumentException("Select an active payment mode.");
        }

        if (draft.BankAccountId is int bankAccountId &&
            !await _repository.IsActiveBankAsync(companyId, bankAccountId))
        {
            throw new ArgumentException("Select an active bank account.");
        }

        if (draft.VehicleId is int vehicleId &&
            !await _repository.IsActiveVehicleAsync(companyId, vehicleId))
        {
            throw new ArgumentException("Select an active vehicle.");
        }

        var allowedSubtypes = draft.BillType switch
        {
            "SALE" => new[] { "TAX_INVOICE", "BILL_OF_SUPPLY" },
            "PURCHASE" => new[] { "TAX_INVOICE", "BILL_OF_SUPPLY" },
            "SALE_RETURN" => new[] { "CREDIT_NOTE" },
            "PURCHASE_RETURN" => new[] { "DEBIT_NOTE" },
            _ => Array.Empty<string>()
        };
        if (!allowedSubtypes.Contains(draft.SubType, StringComparer.Ordinal))
        {
            throw new ArgumentException("Choose a valid bill or return subtype.");
        }
        var isReturn = draft.BillType is "SALE_RETURN" or "PURCHASE_RETURN";
        if (isReturn != (draft.OriginalVoucherId is > 0))
        {
            throw new ArgumentException("Select the original bill for a return.");
        }

        var explicitSplitTotal = draft.PaymentSplits?.Sum(split => split.Amount) ?? 0m;
        if (explicitSplitTotal != decimal.Round(explicitSplitTotal, 2, MidpointRounding.AwayFromZero))
        {
            throw new ArgumentException("Payment split amounts must be limited to two decimal places.");
        }
        if (draft.BrowserGrandTotal is decimal browserGrand &&
            explicitSplitTotal > Step3Money.Round2(browserGrand))
        {
            throw new ArgumentException("Payment splits exceed the bill total.");
        }

        var serverLines = new List<object>();
        foreach (var line in draft.Lines)
        {
            var packs = await _repository.GetItemUnitPacksAsync(companyId, line.ItemId);
            decimal baseQuantity = line.Quantity;
            string? perUnit = null;

            if (!string.IsNullOrWhiteSpace(line.UnitQuantitiesJson))
            {
                baseQuantity = 0m;
                try
                {
                    using var json = JsonDocument.Parse(line.UnitQuantitiesJson);
                    foreach (var unit in json.RootElement.EnumerateArray())
                    {
                        var unitId = unit.TryGetProperty("unit_id", out var idElement)
                            ? idElement.GetInt32()
                            : 0;
                        var quantity = unit.TryGetProperty("quantity", out var qtyElement)
                            ? qtyElement.GetDecimal()
                            : 0m;
                        if (quantity < 0)
                        {
                            throw new ArgumentException("Unit quantities cannot be negative.");
                        }
                        var pack = packs.FirstOrDefault(x => x.UnitId == unitId);
                        if (pack is null)
                        {
                            throw new ArgumentException("The selected unit is not configured for this item.");
                        }
                        baseQuantity += Step3Money.Round3(quantity * pack.BaseQty);
                    }
                }
                catch (JsonException)
                {
                    throw new ArgumentException("The mixed-unit quantities could not be read.");
                }
                baseQuantity = Step3Money.Round3(baseQuantity);
                if (line.BrowserBaseQuantity is decimal browserQuantity &&
                    Math.Abs(browserQuantity - baseQuantity) > 0.001m)
                {
                    throw new ArgumentException(
                        $"The browser quantity differs from the server quantity: {baseQuantity:0.###}.");
                }
            }

            if (line.RateUnitId is int rateUnitId)
            {
                var ratePack = packs.FirstOrDefault(x => x.UnitId == rateUnitId);
                if (ratePack is null)
                {
                    throw new ArgumentException("The selected rate unit is not configured for this item.");
                }
                perUnit = ratePack.UnitSymbol;
            }

            var rateBase = line.Rate;
            if (perUnit is not null)
            {
                var ratePack = packs.FirstOrDefault(x => x.UnitSymbol == perUnit);
                if (ratePack is null || ratePack.BaseQty <= 0)
                {
                    throw new ArgumentException("The selected rate unit is invalid.");
                }
                rateBase = Step3Money.Round3(line.Rate / ratePack.BaseQty);
            }

            var discount = PaymentSplitMath.DiscountPair(
                baseQuantity,
                rateBase,
                line.DiscountPercent,
                line.DiscountAmount);

            serverLines.Add(new
            {
                item_id = line.ItemId,
                qty_primary = Step3Money.Round3(baseQuantity),
                qty_secondary = line.SecondaryQuantity,
                rate = rateBase,
                per_unit = perUnit,
                discount_amount = discount.Amount,
                discount_percent = discount.Percent,
                rate_base = rateBase
            });
        }
        var itemsJson = JsonSerializer.Serialize(serverLines);
        var dispatchJson = SerializeDispatch(draft.Dispatch);
        var paymentSplitsJson = JsonSerializer.Serialize(
            (draft.PaymentSplits ?? Array.Empty<BillPaymentSplitDraft>()).Select(x => new
            {
                payment_mode_id = x.PaymentModeId,
                bank_account_id = x.BankAccountId,
                amount = x.Amount,
                reference_no = EmptyToNull(x.ReferenceNo)
            }));
        var result = await _repository.PostAsync(
            companyId, userId, draft.BillType, draft.Date, draft.PartyId, draft.SubType,
            draft.PaymentModeId, draft.BankAccountId, draft.VehicleId,
            draft.ReferenceNo, draft.ReferenceDate, draft.Narration,
            itemsJson, paymentSplitsJson, dispatchJson, draft.OriginalVoucherId, draft.BCode);
        return new BizLayer.AppModel.BillPostResult(result.VoucherId, result.Number);
    }

    public async Task UpdateDispatchAsync(
        int companyId, long voucherId, string billType,
        BillDispatchDraft dispatch)
    {
        EnsureBillType(billType);
        ValidateDispatch(dispatch);
        var updated = await _repository.UpdateDispatchAsync(
            companyId, voucherId, billType, SerializeDispatch(dispatch));
        if (!updated)
        {
            throw new KeyNotFoundException("The posted bill could not be found.");
        }
    }

    public async Task<BizLayer.AppModel.BillInvoice?> GetInvoiceAsync(int companyId, long voucherId)
    {
        var invoice = await _repository.GetInvoiceAsync(companyId, voucherId);
        if (invoice is null)
        {
            return null;
        }

        return new BizLayer.AppModel.BillInvoice(
            invoice.VoucherId, invoice.VoucherNumber, invoice.VoucherDate, invoice.BillType, invoice.SubType,
            invoice.SellerName, invoice.SellerAddress, invoice.SellerGstin, invoice.SellerPan, invoice.SellerCin,
            invoice.SellerFssai, invoice.SellerState, invoice.SellerMobile, invoice.SellerEmail,
            invoice.SellerBankName, invoice.SellerBankAccount, invoice.SellerIfsc, invoice.SellerBankBranch, invoice.SellerUpi,
            invoice.PartyName, invoice.PartyAddress, invoice.PartyGstin, invoice.PartyPan, invoice.PartyState,
            invoice.PartyStateCode, invoice.ConsigneeName, invoice.ConsigneeAddress, invoice.ConsigneeGstin,
            invoice.ConsigneeState, invoice.PlaceOfSupply, invoice.ReferenceNo, invoice.ReferenceDate,
            invoice.TermsOfPayment, invoice.TermsOfDelivery, invoice.ChequeNo, invoice.ChequeDate, invoice.UpiRef,
            invoice.BuyersOrderNo, invoice.BuyersOrderDate, invoice.DeliveryNoteNo, invoice.DeliveryNoteDate,
            invoice.DispatchDocNo, invoice.DispatchedThrough, invoice.Destination, invoice.MotorVehicleNo,
            invoice.EwayBillNo, invoice.EwayGeneratedAt, invoice.EwayValidUpto, invoice.ApproxDistance,
            invoice.SupplyType, invoice.TransactionType, invoice.DispatchFromAddress, invoice.ShipToAddress,
            invoice.TransporterName, invoice.TransporterDocNo,
            invoice.Taxable, invoice.Cgst, invoice.Sgst, invoice.Igst, invoice.RoundOff, invoice.GrandTotal,
            invoice.AmountInWords, invoice.Remarks,
            invoice.Lines.Select(x => new BillInvoiceLine(
                x.SortOrder, x.ItemName, x.Description, x.HsnSac, x.Quantity, x.Unit,
                x.SecondaryQuantity, x.SecondaryUnit,
                x.Rate, x.Discount, x.Taxable, x.GstRate, x.Cgst, x.Sgst, x.Igst, x.LineTotal)).ToArray(),
            invoice.SellerOwnerName, invoice.SellerStateCode,
            invoice.LrRrNo, invoice.LrRrDate, invoice.EwayModeCode, invoice.EwayGeneratedByGstin,
            invoice.TransporterId, invoice.TransporterDocDate, invoice.EwayVehicleNo, invoice.FromPlace,
            invoice.CewbNo, invoice.DispatchRemarks, invoice.BillDetailsText, invoice.EwayQrImage,
            invoice.TaxAmountInWords, invoice.EwayDocNo, invoice.ConsigneePan);
    }

    private static void ValidateDispatch(BillDispatchDraft dispatch)
    {
        if (dispatch.EwayModeCode is < 1 or > 4)
        {
            throw new ArgumentException("Choose a valid e-Way Bill transport mode.");
        }
        if (dispatch.ApproxDistanceKm is < 0 or > 100000)
        {
            throw new ArgumentException("Approximate distance must be between 0 and 100000 KM.");
        }
        if (dispatch.SupplyType is not (null or "" or "Outward-Supply" or "Inward-Supply"))
        {
            throw new ArgumentException("Choose a valid supply type.");
        }
    }

    private static string SerializeDispatch(BillDispatchDraft dispatch) =>
        JsonSerializer.Serialize(new
        {
            buyers_order_no = EmptyToNull(dispatch.BuyersOrderNo),
            buyers_order_date = DateToken(dispatch.BuyersOrderDate),
            delivery_note_no = EmptyToNull(dispatch.DeliveryNoteNo),
            delivery_note_date = DateToken(dispatch.DeliveryNoteDate),
            dispatch_doc_no = EmptyToNull(dispatch.DispatchDocNo),
            dispatched_through = EmptyToNull(dispatch.DispatchedThrough),
            lr_rr_no = EmptyToNull(dispatch.LrRrNo),
            lr_rr_date = DateToken(dispatch.LrRrDate),
            destination = EmptyToNull(dispatch.Destination),
            motor_vehicle_no = EmptyToNull(dispatch.MotorVehicleNo),
            dispatch_remarks = EmptyToNull(dispatch.DispatchRemarks),
            bill_details_text = EmptyToNull(dispatch.BillDetailsText),
            eway_bill_no = EmptyToNull(dispatch.EwayBillNo),
            eway_doc_no = EmptyToNull(dispatch.EwayDocNo),
            eway_mode_code = dispatch.EwayModeCode,
            eway_generated_at = TimestampToken(dispatch.EwayGeneratedAt),
            eway_generated_by_gstin = EmptyToNull(dispatch.EwayGeneratedByGstin),
            approx_distance_km = dispatch.ApproxDistanceKm,
            eway_valid_upto = TimestampToken(dispatch.EwayValidUpto),
            supply_type = EmptyToNull(dispatch.SupplyType),
            transaction_type = string.IsNullOrWhiteSpace(dispatch.TransactionType)
                ? "Regular" : dispatch.TransactionType.Trim(),
            dispatch_from_addr = EmptyToNull(dispatch.DispatchFromAddress),
            ship_to_name = EmptyToNull(dispatch.ShipToName),
            ship_to_addr = EmptyToNull(dispatch.ShipToAddress),
            ship_to_gstin = EmptyToNull(dispatch.ShipToGstin),
            ship_to_pan = EmptyToNull(dispatch.ShipToPan),
            ship_to_state = EmptyToNull(dispatch.ShipToState),
            transporter_id = EmptyToNull(dispatch.TransporterId),
            transporter_name = EmptyToNull(dispatch.TransporterName),
            transporter_doc_no = EmptyToNull(dispatch.TransporterDocNo),
            transporter_doc_date = DateToken(dispatch.TransporterDocDate),
            eway_vehicle_no = EmptyToNull(dispatch.EwayVehicleNo),
            from_place = EmptyToNull(dispatch.FromPlace),
            cewb_no = EmptyToNull(dispatch.CewbNo)
        });

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? DateToken(DateTime? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? TimestampToken(DateTime? value) =>
        value?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static void EnsureBillType(string billType)
    {
        if (billType is not ("SALE" or "PURCHASE" or "SALE_RETURN" or "PURCHASE_RETURN"))
        {
            throw new ArgumentException("Choose a valid bill or return type.");
        }
    }
}
