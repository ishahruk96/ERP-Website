using Dapper;
using ERP.Common.Models;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public interface IAuditRepository
    {
        /// <summary>Inserts one audit record. Old / new values are serialized to JSON here.</summary>
        Task<long> InsertAsync(AuditLog log, object oldValues, object newValues);
        Task<(IEnumerable<AuditLog> Rows, int Total)> SearchAsync(AuditLogFilter filter);
        Task<IEnumerable<AuditLog>> GetForRecordAsync(string module, string entityName, string recordId, int top = 200);
        Task<IEnumerable<string>> GetDistinctActionsAsync();
    }

    /// <summary>
    /// Append-only access to security.AuditLogs. There is deliberately no update or delete method; the table
    /// also has a trigger that rejects UPDATE and DELETE.
    /// </summary>
    public class AuditRepository : IAuditRepository
    {
        private static SqlConnection CreateConnection()
        {
            return new SqlConnection(ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString);
        }

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatString = "yyyy-MM-dd HH:mm:ss",
            MaxDepth = 4
        };

        private static string ToJson(object value)
        {
            if (value == null) return null;
            var s = value as string;
            if (s != null) return s;
            try { return JsonConvert.SerializeObject(value, JsonSettings); }
            catch (Exception ex) { return "{\"serializationError\":\"" + ex.Message.Replace("\"", "'") + "\"}"; }
        }

        private static string Cut(string value, int length)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= length ? value : value.Substring(0, length);
        }

        public async Task<long> InsertAsync(AuditLog log, object oldValues, object newValues)
        {
            const string sql = @"
                INSERT INTO [security].[AuditLogs]
                    (UserId, UserName, RoleName, Module, Action, EntityName, RecordId, Description, OldValues, NewValues, IsSuccess, IPAddress, UserAgent)
                VALUES (@UserId, @UserName, @RoleName, @Module, @Action, @EntityName, @RecordId, @Description, @OldValues, @NewValues, @IsSuccess, @IPAddress, @UserAgent);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";
            using (var con = CreateConnection())
                return await con.ExecuteScalarAsync<long>(sql, new
                {
                    log.UserId,
                    UserName = Cut(log.UserName, 256),
                    RoleName = Cut(log.RoleName, 256),
                    Module = Cut(log.Module ?? "General", 50),
                    Action = Cut(log.Action ?? "Unknown", 100),
                    EntityName = Cut(log.EntityName, 100),
                    RecordId = Cut(log.RecordId, 100),
                    Description = Cut(log.Description, 1000),
                    OldValues = ToJson(oldValues) ?? log.OldValues,
                    NewValues = ToJson(newValues) ?? log.NewValues,
                    log.IsSuccess,
                    IPAddress = Cut(log.IPAddress, 64),
                    UserAgent = Cut(log.UserAgent, 512)
                });
        }

        public async Task<(IEnumerable<AuditLog> Rows, int Total)> SearchAsync(AuditLogFilter f)
        {
            f = f ?? new AuditLogFilter();
            var page = f.PageNumber < 1 ? 1 : f.PageNumber;
            var size = f.PageSize < 1 || f.PageSize > 500 ? 50 : f.PageSize;
            const string where = @"
                WHERE (@FromDate IS NULL OR EventTime >= @FromDate)
                  AND (@ToDate IS NULL OR EventTime < DATEADD(DAY, 1, @ToDate))
                  AND (@UserName IS NULL OR UserName LIKE '%' + @UserName + '%')
                  AND (@UserId IS NULL OR UserId = @UserId)
                  AND (@Module IS NULL OR Module = @Module)
                  AND (@Action IS NULL OR Action = @Action)
                  AND (@EntityName IS NULL OR EntityName = @EntityName)
                  AND (@RecordId IS NULL OR RecordId = @RecordId)
                  AND (@IsSuccess IS NULL OR IsSuccess = @IsSuccess)
                  AND (@Search IS NULL OR Description LIKE '%' + @Search + '%' OR NewValues LIKE '%' + @Search + '%' OR OldValues LIKE '%' + @Search + '%')";
            var args = new
            {
                FromDate = f.FromDate.HasValue ? f.FromDate.Value.Date : (DateTime?)null,
                ToDate = f.ToDate.HasValue ? f.ToDate.Value.Date : (DateTime?)null,
                UserName = Blank(f.UserName),
                f.UserId,
                Module = Blank(f.Module),
                Action = Blank(f.Action),
                EntityName = Blank(f.EntityName),
                RecordId = Blank(f.RecordId),
                f.IsSuccess,
                Search = Blank(f.Search),
                Skip = (page - 1) * size,
                Take = size
            };
            using (var con = CreateConnection())
            {
                var total = await con.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM [security].[AuditLogs]" + where, args);
                var rows = await con.QueryAsync<AuditLog>("SELECT * FROM [security].[AuditLogs]" + where +
                    " ORDER BY EventTime DESC, AuditLogID DESC OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY", args);
                return (rows, total);
            }
        }

        public async Task<IEnumerable<AuditLog>> GetForRecordAsync(string module, string entityName, string recordId, int top = 200)
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<AuditLog>(@"
                    SELECT TOP (@top) * FROM [security].[AuditLogs]
                    WHERE (@module IS NULL OR Module = @module) AND EntityName = @entityName AND RecordId = @recordId
                    ORDER BY EventTime DESC, AuditLogID DESC", new { module, entityName, recordId, top });
        }

        public async Task<IEnumerable<string>> GetDistinctActionsAsync()
        {
            using (var con = CreateConnection())
                return await con.QueryAsync<string>("SELECT DISTINCT Action FROM [security].[AuditLogs] ORDER BY Action");
        }

        private static string Blank(string s)
        {
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
    }
}
