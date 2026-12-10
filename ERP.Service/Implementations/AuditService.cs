using ERP.Common.Models;
using ERP.Data.Repositories;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERP.Service.Implementations
{
    public interface IAuditService
    {
        /// <summary>Writes an audit record for the current user (taken from the web request).</summary>
        Task LogAsync(string module, string action, string entityName, object recordId, string description,
            object oldValues = null, object newValues = null, bool isSuccess = true);

        /// <summary>Writes an audit record for an explicit actor (login, failed login, background work).</summary>
        Task LogAsAsync(AuditActor actor, string module, string action, string entityName, object recordId, string description,
            object oldValues = null, object newValues = null, bool isSuccess = true);

        Task<(IEnumerable<AuditLog> Rows, int Total)> SearchAsync(AuditLogFilter filter);
        Task<IEnumerable<AuditLog>> GetForRecordAsync(string module, string entityName, object recordId);
        Task<IEnumerable<string>> GetActionsAsync();
    }

    /// <summary>
    /// Audit trail service. Writing an audit record never breaks the business operation that was already
    /// committed: failures are written to the application log instead.
    /// </summary>
    public class AuditService : IAuditService
    {
        private readonly IAuditRepository _repository;
        private readonly IAuditContextProvider _context;

        public AuditService(IAuditRepository repository, IAuditContextProvider context)
        {
            _repository = repository;
            _context = context;
        }

        public Task LogAsync(string module, string action, string entityName, object recordId, string description,
            object oldValues = null, object newValues = null, bool isSuccess = true)
        {
            AuditActor actor = null;
            try { actor = _context?.GetCurrentActor(); } catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("Audit actor could not be read: " + ex.Message); }
            return LogAsAsync(actor, module, action, entityName, recordId, description, oldValues, newValues, isSuccess);
        }

        public async Task LogAsAsync(AuditActor actor, string module, string action, string entityName, object recordId, string description,
            object oldValues = null, object newValues = null, bool isSuccess = true)
        {
            try
            {
                actor = actor ?? new AuditActor();
                await _repository.InsertAsync(new AuditLog
                {
                    UserId = actor.UserId,
                    UserName = actor.UserName,
                    RoleName = actor.RoleName,
                    IPAddress = actor.IPAddress,
                    UserAgent = actor.UserAgent,
                    Module = module,
                    Action = action,
                    EntityName = entityName,
                    RecordId = recordId?.ToString(),
                    Description = description,
                    IsSuccess = isSuccess
                }, oldValues, newValues);
            }
            catch (Exception ex)
            {
                // ERP.Service must not load log4net: its log4net reference differs from the web application's version.
                System.Diagnostics.Trace.TraceError($"Audit write failed: {module}/{action}/{entityName}/{recordId}: {ex}");
            }
        }

        public Task<(IEnumerable<AuditLog> Rows, int Total)> SearchAsync(AuditLogFilter filter)
        {
            return _repository.SearchAsync(filter);
        }

        public Task<IEnumerable<AuditLog>> GetForRecordAsync(string module, string entityName, object recordId)
        {
            return _repository.GetForRecordAsync(module, entityName, recordId?.ToString());
        }

        public Task<IEnumerable<string>> GetActionsAsync()
        {
            return _repository.GetDistinctActionsAsync();
        }
    }
}
