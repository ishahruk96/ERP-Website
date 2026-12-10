using ERP.Common.Models.ViewModels;
using System.Threading.Tasks;

namespace ERP.Service.Interfaces
{
    public interface IDashboardService
    {
        /// <summary>All dashboard figures, charts, alerts and the quick actions allowed for the role.</summary>
        Task<DashboardSummary> GetSummaryAsync(string userName, string roleName, int trendMonths = 12);
    }
}
