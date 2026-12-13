using System.Globalization;
using BizLayer.AppModel;
using ClosedXML.Excel;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
using QRCoder;

namespace BizLedger.Web.Services;

public interface IReportExportService
{
    byte[] ToExcel(string companyName, string title, string subtitle, ReportTable table);
    byte[] ToPdf(string companyName, string title, string subtitle, ReportTable table);
    byte[] ToBillInvoice(BillInvoice invoice);
}

public sealed class ReportExportService : IReportExportService
{
    private const double Margin = 28;
    private const double HeaderHeight = 78;
    private const double FooterHeight = 24;
    private const double HeaderRowHeight = 24;
    private const double CellPadding = 4;

    public byte[] ToExcel(string companyName, string title, string subtitle, ReportTable table)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Report");
        var lastColumn = Math.Max(1, table.Columns.Count);

        worksheet.Range(1, 1, 1, lastColumn).Merge();
        worksheet.Cell(1, 1).Value = companyName;
        worksheet.Cell(1, 1).Style.Font.Bold = true;
        worksheet.Cell(1, 1).Style.Font.FontSize = 16;

        worksheet.Range(2, 1, 2, lastColumn).Merge();
        worksheet.Cell(2, 1).Value = title;
        worksheet.Cell(2, 1).Style.Font.Bold = true;
        worksheet.Cell(2, 1).Style.Font.FontSize = 13;

        worksheet.Range(3, 1, 3, lastColumn).Merge();
        worksheet.Cell(3, 1).Value = subtitle;
        worksheet.Cell(3, 1).Style.Font.FontSize = 10;

        var headerRow = 5;
        for (var column = 0; column < table.Columns.Count; column++)
        {
            var cell = worksheet.Cell(headerRow, column + 1);
            cell.Value = table.Columns[column];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.Black;
            cell.Style.Alignment.WrapText = true;
        }

        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var rowNumber = headerRow + rowIndex + 1;
            var row = table.Rows[rowIndex];
            for (var column = 0; column < table.Columns.Count; column++)
            {
                var cell = worksheet.Cell(rowNumber, column + 1);
                var value = column < row.Count ? row[column] : null;
                SetCellValue(cell, value);
                if (rowIndex % 2 == 1)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F2");
                }

                cell.Style.Border.BottomBorder = XLBorderStyleValues.Hair;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                cell.Style.Alignment.WrapText = true;
            }
        }

        var lastRow = headerRow + table.Rows.Count;
        worksheet.Range(headerRow, 1, Math.Max(headerRow, lastRow), lastColumn).SetAutoFilter();
        worksheet.SheetView.FreezeRows(headerRow);
        worksheet.Columns(1, lastColumn).AdjustToContents();
        foreach (var column in worksheet.Columns(1, lastColumn))
        {
            column.Width = Math.Min(Math.Max(column.Width, 10), 42);
        }

        worksheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        worksheet.PageSetup.FitToPages(1, 0);
        worksheet.PageSetup.Margins.Top = 0.4;
        worksheet.PageSetup.Margins.Bottom = 0.4;
        worksheet.PageSetup.Margins.Left = 0.3;
        worksheet.PageSetup.Margins.Right = 0.3;
        worksheet.PageSetup.SetRowsToRepeatAtTop(1, headerRow);
        worksheet.Style.Font.FontName = "Arial";
        worksheet.Style.Font.FontSize = 10;

        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public byte[] ToPdf(string companyName, string title, string subtitle, ReportTable table)
    {
        using var document = new PdfDocument();
        document.Info.Title = title;
        document.Info.Subject = subtitle;
        document.Info.Author = companyName;

        var regular = new XFont("Arial", 8, XFontStyle.Regular);
        var bold = new XFont("Arial", 8, XFontStyle.Bold);
        var titleFont = new XFont("Arial", 16, XFontStyle.Bold);
        var companyFont = new XFont("Arial", 10, XFontStyle.Bold);
        var subtitleFont = new XFont("Arial", 8, XFontStyle.Regular);
        var pages = new List<PdfPage>();
        var dataRowIndex = 0;
        var page = CreatePage();
        var graphics = XGraphics.FromPdfPage(page);
        var y = DrawTableHeader(graphics, page.Width.Point, table.Columns, companyName, title, subtitle,
            companyFont, titleFont, subtitleFont, bold);

        if (table.Rows.Count == 0)
        {
            graphics.DrawString("No records found.", regular, XBrushes.Black,
                new XRect(Margin, y + 8, page.Width.Point - Margin * 2, 18), XStringFormats.TopLeft);
        }

        foreach (var row in table.Rows)
        {
            var cellLines = new List<string[]>(table.Columns.Count);
            var rowHeight = 0d;
            var columnWidth = (page.Width.Point - Margin * 2) / Math.Max(1, table.Columns.Count);
            for (var column = 0; column < table.Columns.Count; column++)
            {
                var value = column < row.Count ? row[column] : null;
                var text = ReportDisplay.Format(value);
                var lines = WrapText(graphics, text, regular, Math.Max(20, columnWidth - CellPadding * 2));
                cellLines.Add(lines);
                rowHeight = Math.Max(rowHeight, lines.Length * (regular.Size + 2) + CellPadding * 2);
            }

            var pageBottom = page.Height.Point - Margin - FooterHeight;
            if (y + rowHeight > pageBottom)
            {
                graphics.Dispose();
                page = CreatePage();
                graphics = XGraphics.FromPdfPage(page);
                y = DrawTableHeader(graphics, page.Width.Point, table.Columns, companyName, title, subtitle,
                    companyFont, titleFont, subtitleFont, bold);
            }

            if (dataRowIndex % 2 == 1)
            {
                graphics.DrawRectangle(new XSolidBrush(XColor.FromArgb(242, 242, 242)),
                    new XRect(Margin, y, page.Width.Point - Margin * 2, rowHeight));
            }

            for (var column = 0; column < cellLines.Count; column++)
            {
                var x = Margin + column * columnWidth + CellPadding;
                var textY = y + CellPadding;
                foreach (var line in cellLines[column])
                {
                    graphics.DrawString(line, regular, XBrushes.Black,
                        new XPoint(x, textY + regular.Size));
                    textY += regular.Size + 2;
                }
            }

            y += rowHeight;
            graphics.DrawLine(XPens.LightGray, Margin, y, page.Width.Point - Margin, y);
            dataRowIndex++;
        }

        graphics.Dispose();
        for (var index = 0; index < pages.Count; index++)
        {
            using var footerGraphics = XGraphics.FromPdfPage(pages[index]);
            footerGraphics.DrawString(
                $"Page {index + 1} of {pages.Count}",
                subtitleFont, XBrushes.Black,
                new XRect(Margin, pages[index].Height.Point - Margin - 12,
                    pages[index].Width.Point - Margin * 2, 12),
                XStringFormats.TopRight);
        }

        using var output = new MemoryStream();
        document.Save(output);
        return output.ToArray();

        PdfPage CreatePage()
        {
            var newPage = document.AddPage();
            newPage.Size = PdfSharpCore.PageSize.A4;
            newPage.Orientation = PdfSharpCore.PageOrientation.Landscape;
            pages.Add(newPage);
            return newPage;
        }
    }

    public byte[] ToBillInvoice(BillInvoice invoice) => BillInvoicePdfDocument.Create(invoice);

    private byte[] ToBillInvoiceLegacy(BillInvoice invoice)
    {
        using var document = new PdfDocument();
        document.Info.Title = $"Bill of Supply - {invoice.VoucherNumber}";
        document.Info.Subject = "Bill of Supply and e-Way Bill";

        var page1 = document.AddPage();
        page1.Size = PdfSharpCore.PageSize.A4;
        page1.Orientation = PdfSharpCore.PageOrientation.Portrait;
        using (var graphics = XGraphics.FromPdfPage(page1))
        {
            DrawBillPage(graphics, page1, invoice);
        }

        var page2 = document.AddPage();
        page2.Size = PdfSharpCore.PageSize.A4;
        page2.Orientation = PdfSharpCore.PageOrientation.Portrait;
        using (var graphics = XGraphics.FromPdfPage(page2))
        {
            DrawEwayPage(graphics, page2, invoice);
        }

        using var output = new MemoryStream();
        document.Save(output);
        return output.ToArray();
    }

    private static void DrawBillPage(XGraphics g, PdfPage page, BillInvoice invoice)
    {
        var width = page.Width.Point;
        var height = page.Height.Point;
        var m = 28d;
        var regular = new XFont("Arial", 7.5, XFontStyle.Regular);
        var small = new XFont("Arial", 6.5, XFontStyle.Regular);
        var bold = new XFont("Arial", 7.5, XFontStyle.Bold);
        var title = new XFont("Arial", 14, XFontStyle.Bold);
        var y = m;

        g.DrawString("BILL OF SUPPLY", title, XBrushes.Black,
            new XRect(m, y, width - 2 * m, 22), XStringFormats.TopCenter);
        y += 26;

        var leftWidth = (width - 2 * m) * 0.50;
        var rightWidth = width - 2 * m - leftWidth;
        var topHeight = 152d;

        g.DrawRectangle(XPens.Black, m, y, leftWidth, topHeight);
        g.DrawRectangle(XPens.Black, m + leftWidth, y, rightWidth, topHeight);

        var left = m + 6;
        var lineY = y + 8;
        DrawText(g, "Seller", bold, left, lineY);
        lineY += 11;
        DrawText(g, invoice.SellerName, bold, left, lineY);
        lineY += 10;
        foreach (var text in WrapLines(g, invoice.SellerAddress ?? "", regular, leftWidth - 12).Take(3))
        {
            DrawText(g, text, regular, left, lineY);
            lineY += 9;
        }
        DrawText(g, $"GSTIN/UIN: {Text(invoice.SellerGstin)}", regular, left, lineY);
        lineY += 9;
        DrawText(g, $"State: {Text(invoice.SellerState)}", regular, left, lineY);
        lineY += 11;
        DrawText(g, $"FSSAI: {Text(invoice.SellerFssai)}  CIN: {Text(invoice.SellerCin)}", regular, left, lineY);
        lineY += 9;
        DrawText(g, $"PAN: {Text(invoice.SellerPan)}  Mobile: {Text(invoice.SellerMobile)}", regular, left, lineY);
        lineY += 9;
        DrawText(g, $"Email: {Text(invoice.SellerEmail)}", regular, left, lineY);
        lineY += 9;
        DrawText(g, "Consignee (Ship to)", bold, left, lineY);
        lineY += 10;
        DrawText(g, Text(invoice.ConsigneeName ?? invoice.PartyName), bold, left, lineY);
        lineY += 9;
        foreach (var text in WrapLines(g, invoice.ConsigneeAddress ?? invoice.PartyAddress ?? "", regular, leftWidth - 12).Take(3))
        {
            DrawText(g, text, regular, left, lineY);
            lineY += 9;
        }
        lineY += 3;
        DrawText(g, "Buyer (Bill to)", bold, left, lineY);
        lineY += 10;
        DrawText(g, invoice.PartyName, bold, left, lineY);
        lineY += 9;
        foreach (var text in WrapLines(g, invoice.PartyAddress ?? "", regular, leftWidth - 12).Take(2))
        {
            DrawText(g, text, regular, left, lineY);
            lineY += 9;
        }
        DrawText(g, $"GSTIN/UIN: {Text(invoice.PartyGstin)}  PAN: {Text(invoice.PartyPan)}", regular, left, lineY);
        lineY += 9;
        DrawText(g, $"State: {Text(invoice.PartyState)} ({Text(invoice.PartyStateCode)})", regular, left, lineY);

        var rx = m + leftWidth;
        var rw = rightWidth / 2;
        var rh = topHeight / 4;
        for (var i = 0; i < 5; i++)
        {
            g.DrawLine(XPens.Black, rx, y + i * rh, rx + rightWidth, y + i * rh);
        }
        g.DrawLine(XPens.Black, rx + rw, y, rx + rw, y + topHeight);
        DrawMeta(g, rx + 4, y + 5, rw - 8, rh - 8, "Invoice No.", invoice.VoucherNumber, bold, small);
        DrawMeta(g, rx + rw + 4, y + 5, rw - 8, rh - 8, "e-Way Bill No.", Text(invoice.EwayBillNo), bold, small);
        DrawMeta(g, rx + 4, y + rh + 5, rw - 8, rh - 8, "Dated", invoice.VoucherDate.ToString("dd-MMM-yyyy"), bold, small);
        DrawMeta(g, rx + rw + 4, y + rh + 5, rw - 8, rh - 8, "Delivery Note", Text(invoice.DeliveryNoteNo), bold, small);
        DrawMeta(g, rx + 4, y + 2 * rh + 5, rw - 8, rh - 8, "Buyer's Order No.", Text(invoice.BuyersOrderNo), bold, small);
        DrawMeta(g, rx + rw + 4, y + 2 * rh + 5, rw - 8, rh - 8, "Dispatch Doc No.", Text(invoice.DispatchDocNo), bold, small);
        DrawMeta(g, rx + 4, y + 3 * rh + 5, rw - 8, rh - 8, "Dispatched through", Text(invoice.DispatchedThrough), bold, small);
        DrawMeta(g, rx + rw + 4, y + 3 * rh + 5, rw - 8, rh - 8, "Destination / Vehicle", $"{Text(invoice.Destination)} / {Text(invoice.MotorVehicleNo)}", bold, small);

        y += topHeight + 8;
        var tableX = m;
        var tableWidth = width - 2 * m;
        var cols = new[] { 0.06, 0.38, 0.11, 0.10, 0.10, 0.07, 0.18 };
        var headers = new[] { "Sl No.", "Description of Goods", "HSN/SAC", "Quantity", "Rate", "per", "Amount" };
        var rowHeight = 18d;
        var tableTop = y;
        g.DrawRectangle(XPens.Black, tableX, tableTop, tableWidth, rowHeight);
        var cx = tableX;
        for (var i = 0; i < headers.Length; i++)
        {
            var cw = tableWidth * cols[i];
            if (i > 0) g.DrawLine(XPens.Black, cx, tableTop, cx, tableTop + rowHeight);
            DrawText(g, headers[i], bold, cx + 3, tableTop + 5,
                i >= 3 ? cw - 6 : cw - 6,
                i >= 3 ? XStringFormats.TopRight : XStringFormats.TopLeft);
            cx += cw;
        }
        y += rowHeight;

        foreach (var line in invoice.Lines)
        {
            g.DrawRectangle(XPens.Black, tableX, y, tableWidth, rowHeight);
            cx = tableX;
            var values = new[] {
                line.SortOrder.ToString(), line.ItemName, Text(line.HsnSac),
                line.Quantity.ToString("0.###"), line.Rate.ToString("N2"),
                Text(line.Unit), line.LineTotal.ToString("N2")
            };
            for (var i = 0; i < values.Length; i++)
            {
                var cw = tableWidth * cols[i];
                if (i > 0) g.DrawLine(XPens.Black, cx, y, cx, y + rowHeight);
                DrawText(g, values[i], regular, cx + 3, y + 5, cw - 6,
                    i >= 3 ? XStringFormats.TopRight : XStringFormats.TopLeft);
                cx += cw;
            }
            y += rowHeight;
        }
        g.DrawRectangle(XPens.Black, tableX, y, tableWidth, rowHeight);
        cx = tableX;
        for (var i = 0; i < headers.Length - 1; i++) cx += tableWidth * cols[i];
        g.DrawLine(XPens.Black, cx, y, cx, y + rowHeight);
        DrawText(g, "Round off", regular, tableX + 3, y + 5);
        DrawText(g, invoice.RoundOff.ToString("N2"), regular, tableX + tableWidth - 3, y + 5, 100, XStringFormats.TopRight);
        y += rowHeight;

        g.DrawRectangle(XPens.Black, tableX, y, tableWidth, rowHeight);
        cx = tableX;
        for (var i = 0; i < headers.Length - 1; i++) cx += tableWidth * cols[i];
        g.DrawLine(XPens.Black, cx, y, cx, y + rowHeight);
        DrawText(g, "Total", bold, tableX + 3, y + 5);
        DrawText(g, invoice.GrandTotal.ToString("N2"), bold, tableX + tableWidth - 3, y + 5, 100, XStringFormats.TopRight);
        y += rowHeight + 8;

        g.DrawRectangle(XPens.Black, m, y, width - 2 * m, 34);
        DrawText(g, "Amount Chargeable (in words)", bold, m + 5, y + 5);
        DrawText(g, invoice.AmountInWords, regular, m + 5, y + 17);
        y += 42;

        var hsnHeight = 48d;
        g.DrawRectangle(XPens.Black, m, y, width - 2 * m, hsnHeight);
        g.DrawString("HSN/SAC  Taxable Value  CGST  SGST  IGST  Total Tax",
            bold, XBrushes.Black, new XRect(m + 5, y + 5, width - 2 * m - 10, 12), XStringFormats.TopLeft);
        g.DrawLine(XPens.Black, m, y + 20, width - m, y + 20);
        foreach (var line in invoice.Lines)
        {
            g.DrawString($"{Text(line.HsnSac)}  {line.Taxable:N2}  {line.Cgst:N2}  {line.Sgst:N2}  {line.Igst:N2}  {(line.Cgst + line.Sgst + line.Igst):N2}",
                regular, XBrushes.Black, new XRect(m + 5, y + 23, width - 2 * m - 10, 18), XStringFormats.TopLeft);
            y += 13;
        }
        y = Math.Max(y, tableTop + 0);
        y += 35;
        if (y > height - 145) y = height - 145;

        g.DrawRectangle(XPens.Black, m, y, width - 2 * m, 95);
        g.DrawLine(XPens.Black, m + (width - 2 * m) * 0.50, y, m + (width - 2 * m) * 0.50, y + 95);
        DrawText(g, $"Remarks: {Text(invoice.Remarks)}", regular, m + 5, y + 6);
        DrawText(g, $"Company PAN: {Text(invoice.SellerPan)}", regular, m + 5, y + 24);
        DrawText(g, "Company's Bank Details", bold, m + 5, y + 42);
        DrawText(g, $"Bank: {Text(invoice.SellerBankName)}", regular, m + 5, y + 53);
        DrawText(g, $"A/C No.: {Text(invoice.SellerBankAccount)}  IFSC: {Text(invoice.SellerIfsc)}", regular, m + 5, y + 64);
        DrawText(g, $"Branch: {Text(invoice.SellerBankBranch)}  UPI: {Text(invoice.SellerUpi)}", regular, m + 5, y + 75);

        var rightX = m + (width - 2 * m) * 0.50;
        DrawText(g, "For " + invoice.SellerName, bold, rightX + 5, y + 6);
        DrawText(g, "Authorised Signatory", bold, rightX + 5, y + 76);

        g.DrawString("This is a Computer Generated Invoice", regular, XBrushes.Black,
            new XRect(m, height - 34, width - 2 * m, 14), XStringFormats.TopCenter);
    }

    private static void DrawEwayPage(XGraphics g, PdfPage page, BillInvoice invoice)
    {
        var width = page.Width.Point;
        var m = 28d;
        var y = m;
        var regular = new XFont("Arial", 8, XFontStyle.Regular);
        var small = new XFont("Arial", 7, XFontStyle.Regular);
        var bold = new XFont("Arial", 8, XFontStyle.Bold);
        var title = new XFont("Arial", 14, XFontStyle.Bold);

        g.DrawString("e-Way Bill", title, XBrushes.Black,
            new XRect(m, y, width - 2 * m, 24), XStringFormats.TopCenter);
        y += 28;

        var qrSize = 54d;
        var qrText = string.IsNullOrWhiteSpace(invoice.EwayBillNo)
            ? $"INVOICE:{invoice.VoucherNumber}"
            : $"EWAY:{invoice.EwayBillNo}";
        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(qrText, QRCodeGenerator.ECCLevel.M);
        var modules = qrData.ModuleMatrix;
        var moduleCount = modules.Count;
        var moduleSize = qrSize / moduleCount;
        for (var row = 0; row < moduleCount; row++)
        {
            for (var column = 0; column < moduleCount; column++)
            {
                if (modules[row][column])
                {
                    g.DrawRectangle(XBrushes.Black,
                        width - m - qrSize + column * moduleSize,
                        y - 20 + row * moduleSize,
                        moduleSize + 0.15,
                        moduleSize + 0.15);
                }
            }
        }

        DrawText(g, $"Document Number: {invoice.VoucherNumber}", bold, m, y);
        y += 12;
        DrawText(g, $"Document Date: {invoice.VoucherDate:dd-MMM-yyyy}", regular, m, y);
        y += 22;

        g.DrawLine(XPens.Gray, m, y, width - m, y);
        y += 10;
        DrawText(g, "e-Way Bill Details", bold, m, y);
        y += 12;
        var detailLabels = new[] {
            ("e-Way Bill No.", Text(invoice.EwayBillNo)),
            ("Mode", invoice.MotorVehicleNo is null ? "" : "Road"),
            ("Generated Date", invoice.EwayGeneratedAt?.ToString("dd-MMM-yyyy HH:mm") ?? ""),
            ("Generated By", Text(invoice.SellerGstin)),
            ("Approx Distance", invoice.ApproxDistance.HasValue ? $"{invoice.ApproxDistance} KM" : ""),
            ("Valid Upto", invoice.EwayValidUpto?.ToString("dd-MMM-yyyy HH:mm") ?? ""),
            ("Supply Type", Text(invoice.SupplyType)),
            ("Transaction Type", Text(invoice.TransactionType))
        };
        var detailWidth = (width - 2 * m) / 3;
        for (var i = 0; i < detailLabels.Length; i++)
        {
            var col = i % 3;
            var row = i / 3;
            var x = m + col * detailWidth;
            var yy = y + row * 34;
            g.DrawRectangle(XPens.LightGray, x, yy, detailWidth - 4, 28);
            DrawText(g, detailLabels[i].Item1, small, x + 5, yy + 5);
            DrawText(g, detailLabels[i].Item2, bold, x + 5, yy + 16);
        }
        y += 140;

        g.DrawLine(XPens.Gray, m, y, width - m, y);
        y += 10;
        DrawText(g, "Address Details", bold, m, y);
        y += 12;
        var half = (width - 2 * m) / 2;
        g.DrawRectangle(XPens.LightGray, m, y, half - 4, 110);
        g.DrawRectangle(XPens.LightGray, m + half, y, half - 4, 110);
        DrawText(g, "From", small, m + 6, y + 6);
        DrawText(g, invoice.SellerName, bold, m + 6, y + 18);
        foreach (var text in WrapLines(g, invoice.SellerAddress ?? "", regular, half - 16).Take(4))
        {
            y += 10;
            DrawText(g, text, regular, m + 6, y + 18);
        }
        var rightY = y - 22;
        DrawText(g, "Dispatch From", small, m + 6, rightY + 82);
        foreach (var text in WrapLines(g, invoice.DispatchFromAddress ?? invoice.SellerAddress ?? "", regular, half - 16).Take(3))
        {
            rightY += 9;
            DrawText(g, text, regular, m + 6, rightY + 82);
        }

        var tx = m + half;
        var ty = y;
        DrawText(g, "To", small, tx + 6, ty + 6);
        DrawText(g, Text(invoice.PartyName), bold, tx + 6, ty + 18);
        var partyY = ty + 28;
        foreach (var text in WrapLines(g, invoice.PartyAddress ?? "", regular, half - 16).Take(4))
        {
            DrawText(g, text, regular, tx + 6, partyY);
            partyY += 9;
        }
        DrawText(g, "Ship To", small, tx + 6, ty + 82);
        foreach (var text in WrapLines(g, invoice.ShipToAddress ?? invoice.ConsigneeAddress ?? invoice.PartyAddress ?? "", regular, half - 16).Take(3))
        {
            DrawText(g, text, regular, tx + 6, ty + 91);
            ty += 9;
        }
        y += 122;

        g.DrawLine(XPens.Gray, m, y, width - m, y);
        y += 10;
        DrawText(g, "Goods Details", bold, m, y);
        y += 12;
        var cols = new[] { 0.12, 0.44, 0.12, 0.16, 0.16 };
        var headers = new[] { "HSN Code", "Product Name & Description", "Quantity", "Taxable Amt", "Tax Rate" };
        var rh = 20d;
        var tableWidth = width - 2 * m;
        g.DrawRectangle(XPens.Black, m, y, tableWidth, rh);
        var cx = m;
        for (var i = 0; i < headers.Length; i++)
        {
            var cw = tableWidth * cols[i];
            if (i > 0) g.DrawLine(XPens.Black, cx, y, cx, y + rh);
            DrawText(g, headers[i], bold, cx + 3, y + 5, cw - 6,
                i >= 2 ? XStringFormats.TopRight : XStringFormats.TopLeft);
            cx += cw;
        }
        y += rh;
        foreach (var line in invoice.Lines)
        {
            g.DrawRectangle(XPens.Black, m, y, tableWidth, rh);
            cx = m;
            var values = new[] { Text(line.HsnSac), line.ItemName, line.Quantity.ToString("0.###"), line.Taxable.ToString("N2"), $"{line.GstRate:N2}%"};
            for (var i = 0; i < values.Length; i++)
            {
                var cw = tableWidth * cols[i];
                if (i > 0) g.DrawLine(XPens.Black, cx, y, cx, y + rh);
                DrawText(g, values[i], regular, cx + 3, y + 5, cw - 6,
                    i >= 2 ? XStringFormats.TopRight : XStringFormats.TopLeft);
                cx += cw;
            }
            y += rh;
        }
    }

    private static void DrawMeta(XGraphics g, double x, double y, double width, double height,
        string label, string value, XFont labelFont, XFont valueFont)
    {
        DrawText(g, label, labelFont, x, y);
        DrawText(g, value, valueFont, x, y + 12);
    }

    private static void DrawText(XGraphics g, string text, XFont font, double x, double y,
        double width = 0, XStringFormat? format = null)
    {
        if (width <= 0)
        {
            g.DrawString(Text(text), font, XBrushes.Black, new XPoint(x, y + font.Size));
            return;
        }
        g.DrawString(Text(text), font, XBrushes.Black,
            new XRect(x, y, width, font.Size + 4), format ?? XStringFormats.TopLeft);
    }

    private static string[] WrapLines(XGraphics g, string text, XFont font, double width)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = "";
        foreach (var word in words)
        {
            var candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
            var size = g.MeasureString(candidate, font);
            if (size.Width <= width) current = candidate;
            else
            {
                if (!string.IsNullOrEmpty(current)) lines.Add(current);
                current = word;
            }
        }
        if (!string.IsNullOrEmpty(current)) lines.Add(current);
        return lines.ToArray();
    }

    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

    private static double DrawTableHeader(
        XGraphics graphics,
        double pageWidth,
        IReadOnlyList<string> columns,
        string companyName,
        string title,
        string subtitle,
        XFont companyFont,
        XFont titleFont,
        XFont subtitleFont,
        XFont headerFont)
    {
        graphics.DrawString(companyName, companyFont, XBrushes.Black,
            new XPoint(Margin, Margin + 8));
        graphics.DrawString(title, titleFont, XBrushes.Black,
            new XPoint(Margin, Margin + 29));
        graphics.DrawString(subtitle, subtitleFont, XBrushes.Black,
            new XPoint(Margin, Margin + 44));
        graphics.DrawLine(XPens.Black, Margin, Margin + 54, pageWidth - Margin, Margin + 54);

        var tableY = Margin + HeaderHeight - 4;
        var columnWidth = (pageWidth - Margin * 2) / Math.Max(1, columns.Count);
        graphics.DrawRectangle(XBrushes.Black, new XRect(Margin, tableY, pageWidth - Margin * 2, HeaderRowHeight));
        for (var column = 0; column < columns.Count; column++)
        {
            var text = WrapText(graphics, columns[column], headerFont, columnWidth - CellPadding * 2);
            graphics.DrawString(text[0], headerFont, XBrushes.White,
                new XPoint(Margin + column * columnWidth + CellPadding, tableY + 15));
        }

        return tableY + HeaderRowHeight;
    }

    private static string[] WrapText(XGraphics graphics, string value, XFont font, double maxWidth)
    {
        if (string.IsNullOrEmpty(value))
        {
            return new[] { "" };
        }

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var line = "";
        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (graphics.MeasureString(candidate, font).Width <= maxWidth)
            {
                line = candidate;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }

            line = word;
            while (graphics.MeasureString(line, font).Width > maxWidth && line.Length > 1)
            {
                var split = FindFittingPrefix(graphics, line, font, maxWidth);
                lines.Add(line.Substring(0, split));
                line = line.Substring(split);
            }
        }

        if (line.Length > 0 || lines.Count == 0)
        {
            lines.Add(line);
        }

        return lines.ToArray();
    }

    private static int FindFittingPrefix(XGraphics graphics, string text, XFont font, double maxWidth)
    {
        var length = 1;
        while (length < text.Length && graphics.MeasureString(text.Substring(0, length + 1), font).Width <= maxWidth)
        {
            length++;
        }

        return length;
    }

    private static void SetCellValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.Value = "";
                break;
            case DateTime date:
                cell.Value = date;
                cell.Style.NumberFormat.Format = "yyyy-mm-dd";
                break;
            case DateTimeOffset date:
                cell.Value = date.LocalDateTime;
                cell.Style.NumberFormat.Format = "yyyy-mm-dd hh:mm:ss";
                break;
            case decimal number:
                cell.Value = number;
                cell.Style.NumberFormat.Format = "#,##0.00";
                break;
            case int integer:
                cell.Value = integer;
                break;
            case long longInteger:
                cell.Value = longInteger;
                break;
            case bool boolean:
                cell.Value = boolean;
                break;
            default:
                var text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
                cell.Value = text;
                break;
        }
    }
}
