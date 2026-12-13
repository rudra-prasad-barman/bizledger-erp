using System.Globalization;
using BizLayer.AppModel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BizLedger.Web.Services;

internal static class BillInvoicePdfDocument
{
    private const float BorderWidth = 0.6f;
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
    private static readonly InvoicePalette SalePalette = new(
        Color.FromHex("#3b1c8c"),
        Color.FromHex("#0b7a75"),
        "#3b1c8c",
        "#0b7a75",
        Color.FromHex("#f2b84b"),
        Color.FromHex("#24164d"),
        Color.FromHex("#24164d"),
        Color.FromHex("#f4f1fb"),
        Color.FromHex("#e9e4f6"),
        Color.FromHex("#c8bfdc"));
    private static readonly InvoicePalette PurchasePalette = new(
        Color.FromHex("#8a1c4a"),
        Color.FromHex("#c4501b"),
        "#8a1c4a",
        "#c4501b",
        Color.FromHex("#0b7a75"),
        Colors.White,
        Color.FromHex("#4e142f"),
        Color.FromHex("#fff3ed"),
        Color.FromHex("#fbe6dc"),
        Color.FromHex("#d8c0b7"));

    public static byte[] Create(BillInvoice invoice)
    {
        var palette = PaletteFor(invoice);
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                SetupPage(page);
                page.Header().Element(element => InvoiceHeader(element, invoice, palette));
                page.Content().PaddingTop(8).Column(column =>
                {
                    column.Spacing(5);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Element(element => SellerCard(element, invoice, palette));
                        row.ConstantItem(7);
                        row.RelativeItem().Element(element => InvoiceMetaCard(element, invoice, palette));
                    });
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Element(element =>
                            PartyCard(element, invoice, consignee: false, palette: palette));
                        row.ConstantItem(7);
                        row.RelativeItem().Element(element =>
                            PartyCard(element, invoice, consignee: true, palette: palette));
                    });
                    column.Item().Element(element => ItemsTable(element, invoice, palette));
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Element(element => AmountWordsCard(element, invoice, palette));
                        row.ConstantItem(7);
                        row.ConstantItem(190).Element(element => TotalsCard(element, invoice, palette));
                    });
                    column.Item().Element(element => HsnSummary(element, invoice, palette));
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Element(element => BankCard(element, invoice, palette));
                        row.ConstantItem(7);
                        row.RelativeItem().Element(element => SignatoryCard(element, invoice, palette));
                    });
                    if (invoice.BillType is "SALE" or "SALE_RETURN" &&
                        invoice.CompanyQrImage is { Length: > 0 })
                    {
                        column.Item().PaddingTop(4).AlignRight().Row(row =>
                        {
                            row.ConstantItem(56).Height(56).Padding(3)
                                .Border(BorderWidth).BorderColor(palette.Border)
                                .Element(element => element.Image(invoice.CompanyQrImage).FitArea());
                            row.ConstantItem(6);
                            row.ConstantItem(42).AlignMiddle()
                                .Text("Scan QR").FontFamily("Sora").FontSize(7).SemiBold()
                                .FontColor(palette.Text);
                        });
                    }
                });
                page.Footer().PaddingTop(4)
                    .Element(element => InvoiceFooter(element, invoice, palette));
            });

            container.Page(page =>
            {
                SetupPage(page);
                page.Header().Element(element => EwayHeader(element, invoice, palette));
                page.Content().PaddingTop(8).Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Column(details =>
                        {
                            details.Item().Text("DOCUMENT").FontSize(7).SemiBold().FontColor(Colors.Grey.Darken2);
                            details.Item().PaddingTop(3).Text(Display(invoice.VoucherNumber)).FontSize(11).SemiBold();
                            details.Item().PaddingTop(2)
                                .Text($"Document date: {Date(invoice.VoucherDate)}").FontSize(8);
                        });
                    });
                    column.Item().Element(element => SectionTitle(element, "e-Way Bill details", palette));
                    column.Item().Element(element => EwayDetailsGrid(element, invoice));
                    column.Item().Element(element => HorizontalRule(element));
                    column.Item().Element(element => SectionTitle(element, "Address details", palette));
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Element(element =>
                            AddressCard(element, invoice, from: true, palette: palette));
                        row.ConstantItem(8);
                        row.RelativeItem().Element(element =>
                            AddressCard(element, invoice, from: false, palette: palette));
                    });
                    column.Item().Element(element => SectionTitle(element, "Goods details", palette));
                    column.Item().Element(element => GoodsTable(element, invoice, palette));
                    column.Item().Element(element => TransportCard(element, invoice, palette));
                });
                page.Footer().PaddingTop(4).AlignCenter()
                    .Text("e-Way Bill details · Page 2 of 2").FontSize(7).FontColor(Colors.Grey.Darken2);
            });
        });

        return document.GeneratePdf();
    }

    private static void SetupPage(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.MarginHorizontal(25);
        page.MarginVertical(15);
        page.PageColor(Colors.White);
        page.DefaultTextStyle(style => style.FontFamily("Source Serif 4").FontSize(8).FontColor(Colors.Black));
    }

    private static string SlantedHeaderSvg(InvoicePalette palette) =>
        $"<svg xmlns='http://www.w3.org/2000/svg' width='1000' height='147' viewBox='0 0 1000 147' preserveAspectRatio='none'><defs><linearGradient id='header-gradient' x1='0%' y1='0%' x2='100%' y2='0%'><stop offset='0%' stop-color='{palette.StartHex}'/><stop offset='100%' stop-color='{palette.EndHex}'/></linearGradient></defs><path d='M0 0 H1000 V120 L0 147 Z' fill='url(#header-gradient)'/></svg>";

    private static void InvoiceHeader(IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        container.Height(80).Layers(layers =>
        {
            layers.PrimaryLayer().Svg(SlantedHeaderSvg(palette)).FitArea();
            layers.Layer().PaddingHorizontal(12).PaddingTop(7).PaddingBottom(16).Column(column =>
            {
                column.Item().Row(row =>
                {
                    row.RelativeItem().AlignMiddle().Text(Display(invoice.SellerName))
                        .FontFamily("Sora").FontSize(14).Bold().FontColor(Colors.White);
                    row.ConstantItem(112).AlignRight().Element(element => ReceiptBadge(element, invoice, palette));
                });
                column.Item().PaddingTop(3).Row(row =>
                {
                    row.RelativeItem().Text(DocumentTitle(invoice))
                        .FontFamily("Sora").FontSize(8).SemiBold().FontColor(Colors.White);
                    row.RelativeItem().AlignRight()
                        .Text($"{Display(invoice.VoucherNumber)}  ·  {Date(invoice.VoucherDate)}")
                        .FontSize(8).SemiBold().FontColor(Colors.White);
                });
            });
        });
    }

    private static void EwayHeader(IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        container.Height(78).Layers(layers =>
        {
            layers.PrimaryLayer().Svg(SlantedHeaderSvg(palette)).FitArea();
            layers.Layer().PaddingHorizontal(12).PaddingVertical(6).PaddingBottom(15).Row(row =>
            {
                row.RelativeItem().Column(column =>
                {
                    column.Item().Text("e-WAY BILL").FontFamily("Sora")
                        .FontSize(14).Bold().FontColor(Colors.White);
                    column.Item().PaddingTop(3).Text(Display(invoice.SellerName))
                        .FontSize(8).SemiBold().FontColor(Colors.White);
                    column.Item().PaddingTop(2).Text($"e-Way Bill  {Display(invoice.EwayBillNo)}")
                        .FontSize(8).SemiBold().FontColor(Colors.White);
                });
                row.ConstantItem(94).AlignRight().Element(element => QrImage(element, invoice.EwayQrImage));
            });
        });
    }

    private static void SellerCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        Card(container, "SELLER DETAILS", palette, column =>
        {
            column.Item().Text(Display(invoice.SellerName)).FontFamily("Sora").SemiBold().FontSize(9);
            Detail(column, "Address", invoice.SellerAddress);
            Detail(column, "GSTIN / State", Join(invoice.SellerGstin, invoice.SellerState, invoice.SellerStateCode));
            Detail(column, "PAN / CIN / FSSAI", Join(invoice.SellerPan, invoice.SellerCin, invoice.SellerFssai));
            Detail(column, "Contact", Join(invoice.SellerMobile, invoice.SellerEmail));
        });

    private static void InvoiceMetaCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        Card(container, "INVOICE REFERENCES", palette, column =>
        {
            MetaPair(column, "Invoice no.", invoice.VoucherNumber, "Date", Date(invoice.VoucherDate));
            MetaPair(column, "e-Way Bill no.", invoice.EwayBillNo, "Delivery note", invoice.DeliveryNoteNo);
            MetaPair(column, "Buyer's order", invoice.BuyersOrderNo, "Order date", Date(invoice.BuyersOrderDate));
            MetaPair(column, "Dispatch doc.", invoice.DispatchDocNo, "Dispatched through", invoice.DispatchedThrough);
            MetaPair(column, "Destination", invoice.Destination, "Vehicle", First(invoice.MotorVehicleNo, invoice.EwayVehicleNo));
            MetaPair(column, "Reference / place of supply",
                Join(invoice.ReferenceNo, invoice.PlaceOfSupply), "Document type", invoice.SubType.Replace('_', ' '));
        });

    private static void PartyCard(
        IContainer container, BillInvoice invoice, bool consignee, InvoicePalette palette)
    {
        var title = consignee ? "CONSIGNEE · SHIP TO" : "BUYER · BILL TO";
        var name = consignee ? First(invoice.ConsigneeName, invoice.PartyName) : invoice.PartyName;
        var address = consignee
            ? First(invoice.ConsigneeAddress, invoice.ShipToAddress, invoice.PartyAddress)
            : invoice.PartyAddress;
        var gstin = consignee ? First(invoice.ConsigneeGstin, invoice.PartyGstin) : invoice.PartyGstin;
        var state = consignee ? First(invoice.ConsigneeState, invoice.PartyState) : invoice.PartyState;

        Card(container, title, palette, column =>
        {
            column.Item().Text(Display(name))
                .FontFamily("Sora").SemiBold().FontSize(8.5f);
            Detail(column, "Address", address);
            Detail(column, "GSTIN / PAN",
                Join(gstin, consignee ? invoice.ConsigneePan : invoice.PartyPan));
            Detail(column, "State / code", Join(state, invoice.PartyStateCode));
            if (!consignee)
            {
                Detail(column, "Place of supply", invoice.PlaceOfSupply);
            }
        });
    }

    private static void ItemsTable(IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        container.Column(column =>
        {
            column.Item().Element(element => SectionTitle(element, "ITEMS AND CHARGES", palette));
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(28);
                    columns.RelativeColumn(4);
                    columns.ConstantColumn(58);
                    columns.ConstantColumn(62);
                    columns.ConstantColumn(70);
                    columns.ConstantColumn(35);
                    columns.ConstantColumn(78);
                });
                table.Header(header =>
                {
                    HeaderCell(header.Cell(), "SL", palette);
                    HeaderCell(header.Cell(), "DESCRIPTION OF GOODS", palette);
                    HeaderCell(header.Cell(), "HSN / SAC", palette);
                    HeaderCell(header.Cell(), "QUANTITY", palette);
                    HeaderCell(header.Cell(), "RATE", palette);
                    HeaderCell(header.Cell(), "PER", palette);
                    HeaderCell(header.Cell(), "AMOUNT", palette);
                });
                for (var index = 0; index < invoice.Lines.Count; index++)
                {
                    var line = invoice.Lines[index];
                    var rowTint = index % 2 == 0 ? palette.RowTint : Colors.White;
                    BodyCell(table.Cell(), line.SortOrder.ToString(India), palette, rowTint);
                    BodyCell(table.Cell(), ItemDescription(line), palette, rowTint);
                    BodyCell(table.Cell(), Display(line.HsnSac), palette, rowTint);
                    BodyCell(table.Cell(), Quantity(line.Quantity, line.Unit), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(line.Rate), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Display(line.Unit), palette, rowTint);
                    BodyCell(table.Cell(), Money(line.LineTotal), palette, rowTint, right: true);
                }
                if (invoice.Lines.Count == 0)
                {
                    table.Cell().ColumnSpan(7)
                        .Element(element => BodyCell(element, "No item lines were found.", palette, palette.BoxTint));
                }
                table.Cell().ColumnSpan(6).Element(element => FooterCell(element, "ROUND OFF", palette));
                FooterCell(table.Cell(), Money(invoice.RoundOff), palette, right: true);
                table.Cell().ColumnSpan(6).Element(element => FooterCell(element, "TOTAL", palette));
                FooterCell(table.Cell(), Money(invoice.GrandTotal), palette, right: true, strong: true);
            });
        });
    }

    private static void TotalsCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        Card(container, "TOTALS", palette, column =>
        {
            Total(column, "Taxable value", invoice.Taxable);
            Total(column, "CGST", invoice.Cgst);
            Total(column, "SGST", invoice.Sgst);
            Total(column, "IGST", invoice.Igst);
            Total(column, "Round off", invoice.RoundOff);
            column.Item().PaddingTop(5).BackgroundLinearGradient(
                    0, new[] { palette.Start, palette.End })
                .CornerRadius(5).PaddingHorizontal(6).PaddingVertical(5).Row(row =>
                {
                    row.RelativeItem().Text("GRAND TOTAL").FontFamily("Sora").Bold()
                        .FontSize(8).FontColor(Colors.White);
                    row.ConstantItem(74).AlignRight().Text(Money(invoice.GrandTotal)).Bold()
                        .FontSize(9).FontColor(Colors.White);
                });
        });

    private static void HsnSummary(IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        var summaries = invoice.Lines
            .GroupBy(line => new { Hsn = line.HsnSac ?? "-", Rate = line.GstRate })
            .Select(group => new
            {
                group.Key.Hsn,
                group.Key.Rate,
                Taxable = group.Sum(line => line.Taxable),
                Cgst = group.Sum(line => line.Cgst),
                Sgst = group.Sum(line => line.Sgst),
                Igst = group.Sum(line => line.Igst)
            })
            .ToArray();

        container.Column(column =>
        {
            column.Item().Element(element => SectionTitle(element, "HSN / SAC TAX SUMMARY", palette));
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.5f);
                    columns.RelativeColumn(1.1f);
                    columns.RelativeColumn(1.4f);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(1.2f);
                });
                table.Header(header =>
                {
                    HeaderCell(header.Cell(), "HSN / SAC", palette);
                    HeaderCell(header.Cell(), "GST %", palette);
                    HeaderCell(header.Cell(), "TAXABLE", palette);
                    HeaderCell(header.Cell(), "CGST", palette);
                    HeaderCell(header.Cell(), "SGST", palette);
                    HeaderCell(header.Cell(), "IGST", palette);
                    HeaderCell(header.Cell(), "TAX TOTAL", palette);
                });
                for (var index = 0; index < summaries.Length; index++)
                {
                    var summary = summaries[index];
                    var rowTint = index % 2 == 0 ? palette.RowTint : Colors.White;
                    BodyCell(table.Cell(), Display(summary.Hsn), palette, rowTint);
                    BodyCell(table.Cell(), $"{summary.Rate:N2}%", palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(summary.Taxable), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(summary.Cgst), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(summary.Sgst), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(summary.Igst), palette, rowTint, right: true);
                    BodyCell(table.Cell(), Money(summary.Cgst + summary.Sgst + summary.Igst),
                        palette, rowTint, right: true);
                }
                if (summaries.Length == 0)
                {
                    table.Cell().ColumnSpan(7)
                        .Element(element => BodyCell(
                            element, "No HSN / SAC data is available.", palette, palette.BoxTint));
                }
            });
        });
    }

    private static void BankCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        Card(container, "COMPANY PAN AND BANK DETAILS", palette, column =>
        {
            Detail(column, "PAN", invoice.SellerPan);
            Detail(column, "Bank / A/C", Join(invoice.SellerBankName, invoice.SellerBankAccount));
            Detail(column, "Branch / IFSC / UPI", Join(invoice.SellerBankBranch, invoice.SellerIfsc, invoice.SellerUpi));
        });

    private static void SignatoryCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        container.Background(palette.BoxTint).Border(BorderWidth).BorderColor(palette.Border)
            .CornerRadius(7).Padding(6).MinHeight(48).Column(column =>
        {
            column.Item().Text($"For {Display(invoice.SellerName)}").FontFamily("Sora").SemiBold().FontSize(8);
            column.Item().PaddingTop(10);
            column.Item().AlignRight().Text(Display(invoice.SellerOwnerName)).SemiBold().FontSize(8);
            column.Item().AlignRight().Text("Authorised Signatory").FontSize(7).FontColor(Colors.Grey.Darken2);
        });

    private static void EwayDetailsGrid(IContainer container, BillInvoice invoice)
    {
        var details = new (string Label, string? Value)[]
        {
            ("e-Way Bill no.", invoice.EwayBillNo),
            ("Mode", Mode(invoice.EwayModeCode)),
            ("Generated date", DateTime(invoice.EwayGeneratedAt)),
            ("Generated by GSTIN", invoice.EwayGeneratedByGstin),
            ("Approx. distance", invoice.ApproxDistance.HasValue ? $"{invoice.ApproxDistance} KM" : null),
            ("Valid until", DateTime(invoice.EwayValidUpto)),
            ("Supply type", invoice.SupplyType),
            ("Transaction type", invoice.TransactionType),
            ("Document no.", invoice.EwayDocNo)
        };

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn();
            });
            foreach (var (label, value) in details)
            {
                MetaTile(table.Cell(), label, value);
            }
        });
    }

    private static void AddressCard(
        IContainer container, BillInvoice invoice, bool from, InvoicePalette palette)
    {
        Card(container, from ? "FROM / DISPATCH FROM" : "TO / SHIP TO", palette, column =>
        {
            if (from)
            {
                AddressBlock(column, "From", invoice.SellerName, invoice.SellerAddress,
                    invoice.SellerGstin, Join(invoice.SellerState, invoice.SellerStateCode));
                column.Item().PaddingTop(6).Element(element => ThinRule(element));
                AddressBlock(column, "Dispatch from", invoice.SellerName,
                    First(invoice.DispatchFromAddress, invoice.SellerAddress), invoice.SellerGstin, invoice.FromPlace);
            }
            else
            {
                AddressBlock(column, "To", invoice.PartyName, invoice.PartyAddress,
                    invoice.PartyGstin, Join(invoice.PartyState, invoice.PartyStateCode));
                column.Item().PaddingTop(6).Element(element => ThinRule(element));
                AddressBlock(column, "Ship to", First(invoice.ConsigneeName, invoice.PartyName),
                    First(invoice.ShipToAddress, invoice.ConsigneeAddress, invoice.PartyAddress),
                    First(invoice.ConsigneeGstin, invoice.PartyGstin), invoice.Destination);
            }
        });
    }

    private static void AddressBlock(
        ColumnDescriptor column, string title, string? name, string? address, string? gstin, string? state)
    {
        column.Item().Text(title.ToUpperInvariant()).FontSize(6.5f).SemiBold().FontColor(Colors.Grey.Darken2);
        column.Item().PaddingTop(2).Text(Display(name)).FontSize(8).SemiBold();
        column.Item().PaddingTop(1).Text(Display(address)).FontSize(7);
        column.Item().PaddingTop(1).Text($"GSTIN: {Display(gstin)}    State: {Display(state)}").FontSize(7);
    }

    private static void GoodsTable(IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(62);
                columns.RelativeColumn(4);
                columns.ConstantColumn(74);
                columns.ConstantColumn(76);
                columns.ConstantColumn(58);
            });
            table.Header(header =>
            {
                HeaderCell(header.Cell(), "HSN CODE", palette);
                HeaderCell(header.Cell(), "PRODUCT NAME AND DESCRIPTION", palette);
                HeaderCell(header.Cell(), "QUANTITY", palette);
                HeaderCell(header.Cell(), "TAXABLE AMT.", palette);
                HeaderCell(header.Cell(), "TAX RATE", palette);
            });
            for (var index = 0; index < invoice.Lines.Count; index++)
            {
                var line = invoice.Lines[index];
                var rowTint = index % 2 == 0 ? palette.RowTint : Colors.White;
                BodyCell(table.Cell(), Display(line.HsnSac), palette, rowTint);
                BodyCell(table.Cell(), ItemDescription(line), palette, rowTint);
                BodyCell(table.Cell(), Quantity(line.Quantity, line.Unit), palette, rowTint, right: true);
                BodyCell(table.Cell(), Money(line.Taxable), palette, rowTint, right: true);
                BodyCell(table.Cell(), $"{line.GstRate:N2}%", palette, rowTint, right: true);
            }
            if (invoice.Lines.Count == 0)
            {
                table.Cell().ColumnSpan(5)
                    .Element(element => BodyCell(
                        element, "No goods were recorded for this bill.", palette, palette.BoxTint));
            }
        });
    }

    private static void TransportCard(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        Card(container, "TRANSPORT AND MOVEMENT", palette, column =>
        {
            column.Item().Row(row =>
            {
                row.RelativeItem().Element(element => CompactDetail(element, "Transporter", invoice.TransporterName));
                row.RelativeItem().Element(element => CompactDetail(element, "Transporter ID", invoice.TransporterId));
                row.RelativeItem().Element(element => CompactDetail(element, "Transport document",
                    Join(invoice.TransporterDocNo, Date(invoice.TransporterDocDate))));
            });
            column.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem().Element(element => CompactDetail(element, "LR / RR",
                    Join(invoice.LrRrNo, Date(invoice.LrRrDate))));
                row.RelativeItem().Element(element => CompactDetail(element, "Vehicle", First(invoice.EwayVehicleNo, invoice.MotorVehicleNo)));
                row.RelativeItem().Element(element => CompactDetail(element, "Consolidated e-Way Bill", invoice.CewbNo));
            });
            if (!string.IsNullOrWhiteSpace(invoice.DispatchRemarks))
            {
                column.Item().PaddingTop(4).Text($"Remarks: {Display(invoice.DispatchRemarks)}").FontSize(7);
            }
        });

    private static void Card(
        IContainer container, string title, InvoicePalette palette, Action<ColumnDescriptor> content) =>
        container.Background(palette.BoxTint).Border(BorderWidth).BorderColor(palette.Border)
            .CornerRadius(7).Padding(6).Column(column =>
        {
            column.Item().Element(element => DashedHeading(element, title, palette));
            column.Item().PaddingTop(5).Column(content);
        });

    private static void SectionTitle(IContainer container, string title, InvoicePalette palette) =>
        container.Background(palette.TableHeader).CornerRadius(3).PaddingHorizontal(6).PaddingVertical(4)
            .Text(title).FontFamily("Sora").FontSize(7).SemiBold().FontColor(Colors.White);

    private static void DashedHeading(IContainer container, string title, InvoicePalette palette) =>
        container.Column(column =>
        {
            column.Item().Text(title).FontFamily("Sora").FontSize(7).Bold().FontColor(palette.Text);
            column.Item().PaddingTop(2).LineHorizontal(0.7f).LineColor(palette.Accent)
                .LineDashPattern(new[] { 3f, 2f });
        });

    private static void Detail(ColumnDescriptor column, string label, string? value) =>
        column.Item().PaddingTop(1).Row(row =>
        {
            row.ConstantItem(68).Text(label).FontSize(6.5f).SemiBold().FontColor(Colors.Grey.Darken2);
            row.RelativeItem().Text(Display(value)).FontSize(6.8f);
        });

    private static void MetaPair(
        ColumnDescriptor column, string firstLabel, string? firstValue, string secondLabel, string? secondValue) =>
        column.Item().PaddingTop(3).Row(row =>
        {
            row.RelativeItem().Column(item =>
            {
                item.Item().Text(firstLabel).FontSize(6.3f).FontColor(Colors.Grey.Darken2);
                item.Item().PaddingTop(1).Text(Display(firstValue)).FontSize(7).SemiBold();
            });
            row.RelativeItem().Column(item =>
            {
                item.Item().Text(secondLabel).FontSize(6.3f).FontColor(Colors.Grey.Darken2);
                item.Item().PaddingTop(1).Text(Display(secondValue)).FontSize(7).SemiBold();
            });
        });

    private static void MetaTile(IContainer container, string label, string? value) =>
        container.BorderRight(BorderWidth).BorderBottom(BorderWidth).BorderColor(Colors.Grey.Lighten2)
            .PaddingHorizontal(7).PaddingVertical(5).Column(column =>
            {
                column.Item().Text(label.ToUpperInvariant()).FontSize(6.3f).SemiBold()
                    .FontColor(Colors.Grey.Darken2);
                column.Item().PaddingTop(2).Text(Display(value)).FontSize(8).SemiBold();
            });

    private static void HeaderCell(IContainer container, string value, InvoicePalette palette) =>
        container.Background(palette.TableHeader).BorderRight(BorderWidth).BorderColor(Colors.White)
            .PaddingHorizontal(4).PaddingVertical(3).AlignMiddle()
            .Text(value).FontFamily("Sora").FontSize(6.2f).SemiBold().FontColor(Colors.White);

    private static void BodyCell(
        IContainer container, string value, InvoicePalette palette, Color background, bool right = false)
    {
        var cell = container.Background(background).BorderBottom(BorderWidth).BorderColor(palette.Border)
            .PaddingHorizontal(4)
            .PaddingVertical(2).MinHeight(15).AlignMiddle();
        if (right)
        {
            cell.AlignRight().Text(value).FontSize(7);
        }
        else
        {
            cell.Text(value).FontSize(7);
        }
    }

    private static void FooterCell(
        IContainer container, string value, InvoicePalette palette, bool right = false, bool strong = false)
    {
        var content = container.Background(palette.RowTint).BorderTop(BorderWidth).BorderColor(palette.Border)
            .PaddingHorizontal(4).PaddingVertical(2).AlignMiddle();
        if (right)
        {
            var text = content.AlignRight().Text(value).FontSize(7);
            if (strong) text.Bold();
        }
        else
        {
            var text = content.Text(value).FontSize(7);
            if (strong) text.Bold();
        }
    }

    private static void Total(ColumnDescriptor column, string label, decimal amount) =>
        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label).FontSize(7);
            row.ConstantItem(74).AlignRight().Text(Money(amount)).FontSize(7);
        });

    private static void AmountWordsCard(
        IContainer container, BillInvoice invoice, InvoicePalette palette)
    {
        Card(container, "AMOUNT CHARGEABLE IN WORDS", palette, column =>
        {
            column.Item().Text(Display(invoice.AmountInWords)).SemiBold().FontSize(8);
            column.Item().PaddingTop(7).Text("TAX AMOUNT IN WORDS").FontSize(7).SemiBold()
                .FontColor(Colors.Grey.Darken2);
            column.Item().PaddingTop(2).Text(Display(invoice.TaxAmountInWords)).FontSize(7.5f);
        });
    }

    private static void ReceiptBadge(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        container.Background(palette.Accent).CornerRadius(15).PaddingHorizontal(9).PaddingVertical(5)
            .AlignCenter().AlignMiddle()
            .Text(invoice.BillType switch
            {
                "SALE_RETURN" => "SALE CREDIT NOTE",
                "PURCHASE_RETURN" => "PURCHASE DEBIT NOTE",
                "SALE" => "SALE RECEIPT",
                _ => "PURCHASE RECEIPT"
            })
            .FontFamily("Sora").FontSize(7).Bold().FontColor(palette.AccentText);

    private static void InvoiceFooter(IContainer container, BillInvoice invoice, InvoicePalette palette) =>
        container.Height(30).Layers(layers =>
        {
            layers.PrimaryLayer().BackgroundLinearGradient(0, new[] { palette.Start, palette.End });
            layers.Layer().PaddingHorizontal(8).PaddingRight(92).AlignMiddle()
                .Text(invoice.BillType is "SALE" or "SALE_RETURN"
                    ? "This is a computer-generated invoice"
                    : "This is a computer-generated purchase document")
                .FontFamily("Sora").FontSize(6.5f).SemiBold().FontColor(Colors.White);
            layers.Layer().AlignRight().Width(88).Height(30).Background(Colors.White)
                .PaddingHorizontal(4).PaddingVertical(3).AlignCenter().AlignMiddle()
                .Element(element => ReceiptStamp(element, palette));
        });

    private static void ReceiptStamp(IContainer container, InvoicePalette palette) =>
        container.Rotate(-6)
            .Border(1.2f).BorderColor(palette.Accent)
            .Padding(2)
            .Border(0.6f).BorderColor(palette.Accent)
            .PaddingHorizontal(6).PaddingVertical(3)
            .AlignCenter().AlignMiddle()
            .Text("ORIGINAL").FontFamily("Sora").FontSize(6).Bold().FontColor(palette.Text);

    private static InvoicePalette PaletteFor(BillInvoice invoice) =>
        invoice.BillType is "SALE" or "SALE_RETURN" ? SalePalette : PurchasePalette;

    private static string DocumentTitle(BillInvoice invoice) =>
        invoice.SubType switch
        {
            "BILL_OF_SUPPLY" => "BILL OF SUPPLY",
            "CREDIT_NOTE" => "CREDIT NOTE",
            "DEBIT_NOTE" => "DEBIT NOTE",
            _ => "TAX INVOICE"
        };

    private sealed record InvoicePalette(
        Color Start,
        Color End,
        string StartHex,
        string EndHex,
        Color Accent,
        Color AccentText,
        Color TableHeader,
        Color BoxTint,
        Color RowTint,
        Color Border)
    {
        public Color Text { get; } = Color.FromHex("#25202d");
    }

    private static void QrImage(IContainer container, byte[]? image)
    {
        container.Background(Colors.White).Border(1).BorderColor(Colors.Black).Padding(4).Height(82).Width(82)
            .Element(element =>
            {
                if (image is { Length: > 0 })
                {
                    element.Image(image).FitArea();
                }
                else
                {
                    element.Background(Colors.Grey.Lighten4).AlignCenter().AlignMiddle()
                        .Text("QR IMAGE\nNOT UPLOADED").FontSize(7).SemiBold()
                        .FontColor(Colors.Grey.Darken2);
                }
            });
    }

    private static void HorizontalRule(IContainer container) =>
        container.Height(1).Background(Colors.Black);

    private static void ThinRule(IContainer container) =>
        container.Height(0.5f).Background(Colors.Grey.Lighten1);

    private static void CompactDetail(IContainer container, string label, string? value) =>
        container.Column(column =>
        {
            column.Item().Text(label).FontSize(6.3f).FontColor(Colors.Grey.Darken2);
            column.Item().PaddingTop(1).Text(Display(value)).FontSize(7).SemiBold();
        });

    private static string ItemDescription(BillInvoiceLine line)
    {
        var description = string.IsNullOrWhiteSpace(line.Description)
            ? line.ItemName
            : $"{line.ItemName} — {line.Description.Trim()}";
        if (line.SecondaryQuantity is decimal netQuantity)
        {
            description += $" · Net quantity {netQuantity:N3} {Display(line.SecondaryUnit)}";
        }
        return description;
    }

    private static string Quantity(decimal quantity, string? unit) =>
        $"{quantity:N3} {Display(unit)}";

    private static string Money(decimal amount) => amount.ToString("N2", India);

    private static string Date(DateTime? value) =>
        value?.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) ?? "Not provided";

    private static string Date(DateTime value) =>
        value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

    private static string DateTime(DateTime? value) =>
        value?.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture) ?? "Not provided";

    private static string Mode(short? value) => value switch
    {
        1 => "Road",
        2 => "Rail",
        3 => "Air",
        4 => "Ship",
        _ => "Not provided"
    };

    private static string Display(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Not provided" : value.Trim();

    private static string Join(params string?[] values) =>
        string.Join(" · ", values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()));

    private static string First(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "Not provided";
}
