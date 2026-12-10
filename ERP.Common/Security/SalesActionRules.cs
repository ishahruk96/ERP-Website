using System;
using System.Linq;

namespace ERP.Common.Security
{
    /// <summary>
    /// Sales document workflow actions per role (Phase 3, decision D1). SalesManage roles may run every action.
    /// Data-entry roles (User) may only submit their work: send a quotation, convert it to a draft order and
    /// confirm an order. Accepting / rejecting / cancelling, posting or cancelling invoices and credit notes,
    /// deleting drafts and deliveries stay with SalesManage.
    /// </summary>
    public static class SalesActionRules
    {
        private static readonly string[] EntryActions = { "quotation:send", "quotation:convert", "order:confirm" };

        public static bool IsAllowed(string roleName, string documentType, string action)
        {
            if (ErpRoles.IsInGroup(roleName, ErpRoles.SalesManage))
                return true;
            if (!ErpRoles.IsInGroup(roleName, ErpRoles.SalesEntry))
                return false;
            var key = (documentType ?? "").Trim().ToLowerInvariant() + ":" + (action ?? "").Trim().ToLowerInvariant();
            return EntryActions.Contains(key, StringComparer.OrdinalIgnoreCase);
        }
    }
}
