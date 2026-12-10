using ERP.Common.Models;
using ERP.Data.Repositories;
using ERP.Service.Interfaces;
using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public class ReportService : IReportService
    {
        private readonly IReportRepository _reportRepository;

        public ReportService(IReportRepository reportRepository)
        {
            _reportRepository = reportRepository;
        }
        public async Task<IEnumerable<FinancialReportItem>> GetIncomeStatement(int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate)
        {
            return await _reportRepository.GetIncomeStatement(orgId, projectId, fromDate, toDate);
        } 
        public async Task<IEnumerable<FinancialReportItem>> GetBalanceSheetAsync(int? orgId, int? projectId, DateTime? fromDate, DateTime? toDate)
        {
            return await _reportRepository.GetBalanceSheetAsync(orgId, projectId, fromDate, toDate);
        }
        //public async Task<IEnumerable<CashFlowItem>> GetCashFlowReportAsync(int? orgId, int? projectId, DateTime? startDate, DateTime? endDate)
        //{
        //    return await _reportRepository.GetCashFlowReportAsync(orgId, projectId, startDate, endDate);
        //}

        //public async Task<CashFlowReport> GetCashFlowReportAsync(ReportFilter filter)
        //{
        //    return await _reportRepository.GetCashFlowReportAsync(filter);
        //} 
        public async Task<List<CashFlowReport>> GetCashFlowReportAsync(ReportFilter filter)
        {
            return await _reportRepository.GetCashFlowReportAsync(filter);
        }
        public async Task<IEnumerable<Project>> GetProjectsAsync()
        {
            return await _reportRepository.GetProjectsAsync();
        }
        public async Task<IEnumerable<Organization>> GetOrganizationsAsync()
        {
            return await _reportRepository.GetOrganizationsAsync();
        }

        public async Task<BalanceSheetReport> GetBalanceSheetReportAsync(ReportFilter filter)
        {
            return await _reportRepository.GetBalanceSheetReportAsync(filter);
        }
        public async Task<IEnumerable<string>> GetAccountCategoriesAsync()
        {
            return await _reportRepository.GetAccountCategoriesAsync();
        }
          public async Task<List<CashFlowAll>> GetCashFlowAllAsync(ReportFilter filter)
        {
            return await _reportRepository.GetCashFlowAllAsync(filter);
        }
         public async Task<IEnumerable<CashFlowAll>> GetCashFlowAllByFucAsync(ReportFilter filter)
        {
            return await _reportRepository.GetCashFlowAllByFucAsync(filter);
        }
          public async Task<decimal> GetCashAtBeginningAsync(ReportFilter filter)
        {
            return await _reportRepository.GetCashAtBeginningAsync(filter);
        }
        public async Task<GLReportResponse> GetGeneralLedgerReport(GLFilterModel filter)
        {
            return await _reportRepository.GetGeneralLedgerReport(filter);
        }
        public async Task<GLReportResponse> GetGeneralLedgerReportWithPagination(GLFilterModel filter)
        {
            return await _reportRepository.GetGeneralLedgerReportWithPagination(filter);
        }
        public async Task<GLFilterData> GetFilterData()
        {
            return await _reportRepository.GetFilterData();
        }
        public async Task<JournalEntryResponse> GetJournalEntries(JournalEntryFilterModel filter)
        {
            return await _reportRepository.GetJournalEntries(filter);
        }
        public async Task<ARAgingResponse> GetARAgingReportAsync(ARAgingFilterModel filter)

        {
            return await _reportRepository.GetARAgingReportAsync(filter);
        }

    }
}