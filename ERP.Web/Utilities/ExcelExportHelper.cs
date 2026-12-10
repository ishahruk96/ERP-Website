// ERP.Web/Utilities/ExcelExportHelper.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;

namespace ERP.Web.Utilities
{
    public static class ExcelExportHelper
    {
        public static byte[] ExportToExcel<T>(
            List<T> data,
            string worksheetName = "Data",
            Dictionary<string, string> columnMappings = null,
            List<string> excludeProperties = null)
        {
            if (data == null || !data.Any())
                throw new ArgumentException("No data found for export");

            try
            {
                using (var workbook = new XLWorkbook())
                {
                    var worksheet = workbook.Worksheets.Add(worksheetName);

                    var properties = typeof(T).GetProperties()
                        .Where(p => excludeProperties == null || !excludeProperties.Contains(p.Name))
                        .ToList();

                    var headers = columnMappings != null
                        ? properties.Select(p => columnMappings.ContainsKey(p.Name) ? columnMappings[p.Name] : p.Name).ToArray()
                        : properties.Select(p => p.Name).ToArray();

                    // Header row
                    for (int i = 0; i < headers.Length; i++)
                    {
                        var cell = worksheet.Cell(1, i + 1);
                        cell.Value = headers[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.LightGray;
                        cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }

                    // Data rows
                    for (int row = 0; row < data.Count; row++)
                    {
                        for (int col = 0; col < properties.Count; col++)
                        {
                            var value = properties[col].GetValue(data[row]);
                            var cell = worksheet.Cell(row + 2, col + 1);

                            if (value == null)
                            {
                                cell.SetValue(string.Empty);
                            }
                            else
                            {
                                var type = Nullable.GetUnderlyingType(properties[col].PropertyType) ?? properties[col].PropertyType;

                                if (type == typeof(DateTime))
                                    cell.SetValue((DateTime)Convert.ChangeType(value, typeof(DateTime)));
                                else if (type == typeof(decimal) || type == typeof(double) || type == typeof(float))
                                    cell.SetValue(Convert.ToDecimal(value));
                                else if (type == typeof(int) || type == typeof(long))
                                    cell.SetValue(Convert.ToInt64(value));
                                else if (type == typeof(bool))
                                    cell.SetValue((bool)value ? "Yes" : "No");
                                else
                                    cell.SetValue(value.ToString());
                            }

                            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

                            // Formatting
                            if (value is decimal || value is double || value is float)
                                cell.Style.NumberFormat.Format = "#,##0.00";
                            else if (value is int || value is long)
                                cell.Style.NumberFormat.Format = "0";
                            else if (value is DateTime)
                                cell.Style.DateFormat.Format = "dd-MMM-yyyy";
                        }
                    }

                    worksheet.Columns().AdjustToContents();

                    using (var ms = new MemoryStream())
                    {
                        workbook.SaveAs(ms);
                        return ms.ToArray();
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Excel export failed: {ex.Message}", ex);
            }
        }
    }
}