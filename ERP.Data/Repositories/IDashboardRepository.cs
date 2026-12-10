using ERP.Common.Models.ViewModels;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IDashboardRepository
    {
        /// <summary>
        /// Loads all KPI figures, charts and recent activity for the main dashboard.
        /// Alerts / quick actions are added by the service layer.
        /// </summary>
        Task<DashboardSummary> GetSummaryAsync(int trendMonths);
    }
}
