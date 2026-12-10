// ERP.Web/Utilities/PdfExportHelper.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Mvc;
//using DocumentFormat.OpenXml.Office2010.PowerPoint;
//using DocumentFormat.OpenXml.Wordprocessing;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace ERP.Web.Utilities
{
    public static class PdfExportHelper
    {
        public static byte[] ExportToPdf<T>(
            List<T> data,
            string title,
            Dictionary<string, string> columnMappings,
            List<string> excludeProperties = null)
        {
            if (data == null || !data.Any())
                throw new ArgumentException("No data found for export");

            using (var ms = new MemoryStream())
            {
                var document = new Document(PageSize.A4.Rotate(), 10, 10, 10, 10);
                var writer = PdfWriter.GetInstance(document, ms);
                document.Open();

                // Title
                var titleFont = FontFactory.GetFont("Arial", 16, Font.BOLD);
                var titleParagraph = new Paragraph(title, titleFont);
                titleParagraph.Alignment = Element.ALIGN_CENTER;
                titleParagraph.SpacingAfter = 10;
                document.Add(titleParagraph);

                // Date
                var dateFont = FontFactory.GetFont("Arial", 10);
                var dateParagraph = new Paragraph($"Generated: {DateTime.Now:dd-MMM-yyyy HH:mm}", dateFont);
                dateParagraph.Alignment = Element.ALIGN_RIGHT;
                dateParagraph.SpacingAfter = 10;
                document.Add(dateParagraph);

                // Table
                var properties = typeof(T).GetProperties()
                    .Where(p => excludeProperties == null || !excludeProperties.Contains(p.Name))
                    .ToList();

                var headers = columnMappings != null
                    ? properties.Select(p => columnMappings.ContainsKey(p.Name) ? columnMappings[p.Name] : p.Name).ToArray()
                    : properties.Select(p => p.Name).ToArray();

                var table = new PdfPTable(headers.Length);
                table.WidthPercentage = 100;

                // Headers
                foreach (var header in headers)
                {
                    var cell = new PdfPCell(new Phrase(header, FontFactory.GetFont("Arial", 10, Font.BOLD)));
                    cell.BackgroundColor = BaseColor.LIGHT_GRAY;
                    cell.HorizontalAlignment = Element.ALIGN_CENTER;
                    cell.Padding = 5;
                    table.AddCell(cell);
                }

                // Data
                foreach (var item in data)
                {
                    foreach (var prop in properties)
                    {
                        var value = prop.GetValue(item);
                        var cellText = value?.ToString() ?? string.Empty;

                        var cell = new PdfPCell(new Phrase(cellText, FontFactory.GetFont("Arial", 9)));
                        cell.Padding = 4;

                        if (value is decimal || value is double || value is float)
                            cell.HorizontalAlignment = Element.ALIGN_RIGHT;
                        else
                            cell.HorizontalAlignment = Element.ALIGN_LEFT;

                        table.AddCell(cell);
                    }
                }

                document.Add(table);
                document.Close();

                return ms.ToArray();
            }
        }
    }
}