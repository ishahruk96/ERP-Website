using Dapper;
using ERP.Common.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Data.Repositories
{
    public partial class HRRepository : IHRRepository
    {
        private SqlConnection CreateConnection()
        {
            string connectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            return new SqlConnection(connectionString);
        }

        #region Department

        public async Task<IEnumerable<Department>> GetAllDepartmentsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM [HR].[Departments] ORDER BY DepartmentID DESC";
                    return await conn.QueryAsync<Department>(sql);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving department list", ex);
            }
        }

        public async Task<Department> GetDepartmentByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM [HR].[Departments] WHERE DepartmentID = @Id";
                    return await conn.QueryFirstOrDefaultAsync<Department>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving department details", ex);
            }
        }

        public async Task<bool> CreateDepartmentAsync(Department department)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"INSERT INTO [HR].[Departments] 
                               (DepartmentName, Description, IsActive, CreatedDate)
                               VALUES (@DepartmentName, @Description, @IsActive, @CreatedDate)";

                    int rows = await conn.ExecuteAsync(sql, department);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating department", ex);
            }
        }

        public async Task<bool> UpdateDepartmentAsync(Department department)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"UPDATE [HR].[Departments]
                               SET DepartmentName = @DepartmentName,
                                   Description = @Description,
                                   IsActive = @IsActive
                               WHERE DepartmentID = @DepartmentID";

                    int rows = await conn.ExecuteAsync(sql, department);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating department", ex);
            }
        }

        public async Task<bool> DeleteDepartmentAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "DELETE FROM [HR].[Departments] WHERE DepartmentID = @Id";
                    int rows = await conn.ExecuteAsync(sql, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting department", ex);
            }
        }

        #endregion

        #region Designation

        public async Task<IEnumerable<Designation>> GetAllDesignationsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    //string query = "SELECT * FROM [HR].[Designations] ORDER BY DesignationID DESC";
                    string query = @"
                SELECT d.DesignationID, d.DesignationName, d.DepartmentID, d.IsActive,
                       dept.DepartmentName
                FROM HR.Designations d
                INNER JOIN HR.Departments dept ON d.DepartmentID = dept.DepartmentID
                ORDER BY d.DesignationID DESC";

                    return await conn.QueryAsync<Designation>(query);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving designation list", ex);
            }
        }

        public async Task<Designation> GetDesignationByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    //string query = "SELECT * FROM [HR].[Designations] WHERE DesignationID = @Id";

                    string query = @"
                        SELECT d.DesignationID, d.DesignationName, d.DepartmentID, d.IsActive,
                               dept.DepartmentName
                        FROM HR.Designations d
                        INNER JOIN HR.Departments dept ON d.DepartmentID = dept.DepartmentID
                        WHERE d.DesignationID = @Id";


                    return await conn.QueryFirstOrDefaultAsync<Designation>(query, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving designation details", ex);
            }
        }

        public async Task<bool> CreateDesignationAsync(Designation model)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"INSERT INTO [HR].[Designations]
                                 (DesignationName, DepartmentID, IsActive)
                                 VALUES (@DesignationName, @DepartmentID, @IsActive)";

                    int rows = await conn.ExecuteAsync(query, model);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating designation", ex);
            }
        }

        public async Task<bool> UpdateDesignationAsync(Designation model)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"UPDATE [HR].[Designations]
                                 SET DesignationName = @DesignationName,
                                     DepartmentID = @DepartmentID,
                                     IsActive = @IsActive
                                 WHERE DesignationID = @DesignationID";

                    int rows = await conn.ExecuteAsync(query, model);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating designation", ex);
            }
        }

        public async Task<bool> DeleteDesignationAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = "DELETE FROM [HR].[Designations] WHERE DesignationID = @Id";

                    int rows = await conn.ExecuteAsync(query, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting designation", ex);
            }
        }


        #endregion

        #region employee
        // ---------------- Locations CRUD ----------------
        public async Task<IEnumerable<Location>> GetAllLocationsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM HR.Locations ORDER BY LocationID DESC";
                    return await conn.QueryAsync<Location>(sql);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving locations", ex);
            }
        }

        public async Task<Location> GetLocationByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM HR.Locations WHERE LocationID = @Id";
                    return await conn.QueryFirstOrDefaultAsync<Location>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving location", ex);
            }
        }

        public async Task<int> CreateLocationAsync(Location location, IDbTransaction txn = null, IDbConnection conn = null)
        {
            // returns new LocationID
            var closeConn = false;
            try
            {
                if (conn == null)
                {
                    conn = CreateConnection();
                    await ((SqlConnection)conn).OpenAsync();
                    closeConn = true;
                }

                string sql = @"
                INSERT INTO HR.Locations (LocationName, Address, City, Country)
                VALUES (@LocationName, @Address, @City, @Country);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

                var newId = await conn.QuerySingleAsync<int>(sql, location, txn);
                return newId;
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating location", ex);
            }
            finally
            {
                if (closeConn && conn != null)
                {
                    conn.Close();
                    conn.Dispose();
                }
            }
        }

        // ---------------- EmployeeDocuments CRUD (helper) ----------------
        public async Task<IEnumerable<EmployeeDocument>> GetDocumentsByEmployeeIdsAsync(IEnumerable<int> employeeIds)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM HR.EmployeeDocuments WHERE EmployeeID IN @Ids ORDER BY UploadedDate DESC";
                    return await conn.QueryAsync<EmployeeDocument>(sql, new { Ids = employeeIds.ToArray() });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving employee documents", ex);
            }
        }

        public async Task<IEnumerable<EmployeeDocument>> GetDocumentsByEmployeeIdAsync(int employeeId)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = "SELECT * FROM HR.EmployeeDocuments WHERE EmployeeID = @EmpId ORDER BY UploadedDate DESC";
                    return await conn.QueryAsync<EmployeeDocument>(sql, new { EmpId = employeeId });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving employee documents", ex);
            }
        }

        public async Task<bool> InsertDocumentsAsync(IEnumerable<EmployeeDocument> documents, IDbTransaction txn, IDbConnection conn)
        {
            if (documents == null || !documents.Any()) return true;
            try
            {
                string sql = @"
                INSERT INTO HR.EmployeeDocuments (EmployeeID, DocumentName, FilePath, UploadedDate)
                VALUES (@EmployeeID, @DocumentName, @FilePath, @UploadedDate)";
                int rows = await conn.ExecuteAsync(sql, documents, txn);
                return rows >= documents.Count();
            }
            catch (Exception ex)
            {
                throw new Exception("Error inserting employee documents", ex);
            }
        }

        public async Task<bool> DeleteDocumentsByEmployeeIdAsync(int employeeId, IDbTransaction txn, IDbConnection conn)
        {
            try
            {
                string sql = "DELETE FROM HR.EmployeeDocuments WHERE EmployeeID = @EmpId";
                int rows = await conn.ExecuteAsync(sql, new { EmpId = employeeId }, txn);
                return rows >= 0;
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting employee documents", ex);
            }
        }

        // ---------------- Employees (complex operations) ----------------

        // Get all employees along with department, designation and location and documents
        public async Task<IEnumerable<EmployeeFullModel>> GetAllEmployeesAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"
                    SELECT e.EmployeeID, e.EmployeeCode, e.FirstName, e.LastName,
                           e.Gender, e.DateOfBirth, e.Email, e.Phone, e.HireDate,
                           e.DepartmentID, e.DesignationID, e.LocationID, e.SupervisorID,
                           e.UserId, e.IsActive, e.CreatedDate, e.TerminationDate, e.TerminationReason,
                           dept.DepartmentName,
                           des.DesignationName,
                           loc.LocationName, loc.Address, loc.City, loc.Country
                    FROM HR.Employees e
                    LEFT JOIN HR.Departments dept ON e.DepartmentID = dept.DepartmentID
                    LEFT JOIN HR.Designations des ON e.DesignationID = des.DesignationID
                    LEFT JOIN HR.Locations loc ON e.LocationID = loc.LocationID
                    ORDER BY e.EmployeeID DESC;";

                    var employees = (await conn.QueryAsync<EmployeeFullModel>(sql)).ToList();

                    if (!employees.Any())
                        return employees;

                    var employeeIds = employees.Select(x => x.EmployeeID).ToArray();
                    var docs = (await GetDocumentsByEmployeeIdsAsync(employeeIds)).ToList();

                    // Assign documents to each employee
                    foreach (var emp in employees)
                    {
                        emp.Documents = docs.Where(d => d.EmployeeID == emp.EmployeeID).ToList();
                    }

                    return employees;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving employees", ex);
            }
        }

        // Get single employee by id with joined names and documents
        public async Task<EmployeeFullModel> GetEmployeeByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"
                    SELECT e.EmployeeID, e.EmployeeCode, e.FirstName, e.LastName,
                           e.Gender, e.DateOfBirth, e.Email, e.Phone, e.HireDate,
                           e.DepartmentID, e.DesignationID, e.LocationID, e.SupervisorID,
                           e.UserId, e.IsActive, e.CreatedDate, e.TerminationDate, e.TerminationReason,
                           dept.DepartmentName,
                           des.DesignationName,
                           loc.LocationName, loc.Address, loc.City, loc.Country
                    FROM HR.Employees e
                    LEFT JOIN HR.Departments dept ON e.DepartmentID = dept.DepartmentID
                    LEFT JOIN HR.Designations des ON e.DesignationID = des.DesignationID
                    LEFT JOIN HR.Locations loc ON e.LocationID = loc.LocationID
                    WHERE e.EmployeeID = @Id;";

                    var emp = await conn.QueryFirstOrDefaultAsync<EmployeeFullModel>(sql, new { Id = id });
                    if (emp == null) return null;

                    emp.Documents = (await GetDocumentsByEmployeeIdAsync(emp.EmployeeID)).ToList();
                    return emp;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving employee details", ex);
            }
        }

        // Create Employee (Employee + optional new Location + Documents) - transactional
        public async Task<bool> CreateEmployeeFullAsync(EmployeeFullModel model)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    await conn.OpenAsync();
                    using (var txn = conn.BeginTransaction())
                    {
                        try
                        {
                            // 1) If LocationID not supplied (0) but we have location details, create location
                            if ((model.LocationID == 0) && (!string.IsNullOrWhiteSpace(model.LocationName)))
                            {
                                var location = new Location
                                {
                                    LocationName = model.LocationName,
                                    Address = model.Address,
                                    City = model.City,
                                    Country = model.Country
                                };
                                int newLocationId = await CreateLocationAsync(location, txn, conn);
                                model.LocationID = newLocationId;
                            }


                            // 2) Insert Employee
                            string insertEmployeeSql = @"
                            INSERT INTO HR.Employees
                            (EmployeeCode, FirstName, LastName, Gender, DateOfBirth, Email, Phone, HireDate,
                             DepartmentID, DesignationID, LocationID, SupervisorID, UserId, IsActive, CreatedDate)
                            VALUES
                            (@EmployeeCode, @FirstName, @LastName, @Gender, @DateOfBirth, @Email, @Phone, @HireDate,
                             @DepartmentID, @DesignationID, @LocationID, @SupervisorID, @UserId, @IsActive, @CreatedDate);
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                            var employeeParams = new
                            {
                                model.EmployeeCode,
                                model.FirstName,
                                model.LastName,
                                model.Gender,
                                model.DateOfBirth,
                                model.Email,
                                model.Phone,
                                model.HireDate,
                                model.DepartmentID,
                                model.DesignationID,
                                model.LocationID,
                                model.SupervisorID,
                                model.UserId,
                                model.IsActive,
                                CreatedDate = DateTime.UtcNow
                            };

                            int newEmployeeId = await conn.QuerySingleAsync<int>(insertEmployeeSql, employeeParams, txn);

                            // 3) Insert Documents (if any)
                            if (model.Documents != null && model.Documents.Any())
                            {
                                // set EmployeeID and UploadedDate
                                foreach (var doc in model.Documents)
                                {
                                    doc.EmployeeID = newEmployeeId;
                                    doc.UploadedDate = DateTime.UtcNow;
                                }

                                bool docsOk = await InsertDocumentsAsync(model.Documents, txn, conn);
                                if (!docsOk)
                                    throw new Exception("Failed to insert employee documents");
                            }

                            txn.Commit();
                            return true;
                        }
                        catch
                        {
                            txn.Rollback();
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating employee", ex);
            }
        }

        // Update Employee (employee + location optional create + replace documents) - transactional
        public async Task<bool> UpdateEmployeeFullAsync(EmployeeFullModel model)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    await conn.OpenAsync();
                    using (var txn = conn.BeginTransaction())
                    {
                        try
                        {
                            // 1) If LocationID not supplied (0) but location details present -> create location and set ID
                            if ((model.LocationID == 0) && (!string.IsNullOrWhiteSpace(model.LocationName)))
                            {
                                var location = new Location
                                {
                                    LocationName = model.LocationName,
                                    Address = model.Address,
                                    City = model.City,
                                    Country = model.Country
                                };
                                int newLocationId = await CreateLocationAsync(location, txn, conn);
                                model.LocationID = newLocationId;
                            }

                            // 2) Update employee
                            string updateSql = @"
                            UPDATE HR.Employees
                            SET EmployeeCode = @EmployeeCode,
                                FirstName = @FirstName,
                                LastName = @LastName,
                                Gender = @Gender,
                                DateOfBirth = @DateOfBirth,
                                Email = @Email,
                                Phone = @Phone,
                                HireDate = @HireDate,
                                DepartmentID = @DepartmentID,
                                DesignationID = @DesignationID,
                                LocationID = @LocationID,
                                SupervisorID = @SupervisorID,
                                UserId = @UserId,
                                IsActive = @IsActive
                            WHERE EmployeeID = @EmployeeID";

                            var updateParams = new
                            {
                                model.EmployeeCode,
                                model.FirstName,
                                model.LastName,
                                model.Gender,
                                model.DateOfBirth,
                                model.Email,
                                model.Phone,
                                model.HireDate,
                                model.DepartmentID,
                                model.DesignationID,
                                LocationID = model.LocationID == 0 ? (int?)null : model.LocationID,
                                model.SupervisorID,
                                model.UserId,
                                model.IsActive,
                                model.EmployeeID
                            };

                            int rows = await conn.ExecuteAsync(updateSql, updateParams, txn);
                            if (rows <= 0)
                                throw new Exception("Employee update failed or employee not found");

                            // 3) Documents: for simplicity delete existing and insert new list
                            bool delOk = await DeleteDocumentsByEmployeeIdAsync(model.EmployeeID, txn, conn);
                            if (!delOk)
                                throw new Exception("Failed to delete previous documents");

                            if (model.Documents != null && model.Documents.Any())
                            {
                                foreach (var doc in model.Documents)
                                {
                                    doc.EmployeeID = model.EmployeeID;
                                    doc.UploadedDate = DateTime.UtcNow;
                                }
                                bool insertOk = await InsertDocumentsAsync(model.Documents, txn, conn);
                                if (!insertOk)
                                    throw new Exception("Failed to insert new documents");
                            }

                            txn.Commit();
                            return true;
                        }
                        catch
                        {
                            txn.Rollback();
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating employee", ex);
            }
        }

        // Delete employee (delete documents then employee)
        public async Task<bool> DeleteEmployeeAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    await conn.OpenAsync();
                    using (var txn = conn.BeginTransaction())
                    {
                        try
                        {
                            // delete docs
                            await conn.ExecuteAsync("DELETE FROM HR.EmployeeDocuments WHERE EmployeeID = @Id", new { Id = id }, txn);

                            // delete employee
                            int rows = await conn.ExecuteAsync("DELETE FROM HR.Employees WHERE EmployeeID = @Id", new { Id = id }, txn);
                            txn.Commit();
                            return rows > 0;
                        }
                        catch
                        {
                            txn.Rollback();
                            throw;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting employee", ex);
            }
        }


        #endregion

        #region Job Posting

        // ------------------- Job Posting Section --------------------

        public async Task<IEnumerable<JobPosting>> GetAllJobPostingsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"SELECT jp.*, d.DepartmentName
                               FROM [HR].[JobPostings] jp
                               INNER JOIN [HR].[Departments] d ON jp.DepartmentID = d.DepartmentID
                               ORDER BY jp.JobID DESC";

                    return await conn.QueryAsync<JobPosting>(sql);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving Job Posting list", ex);
            }
        }

        public async Task<JobPosting> GetJobPostingByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"SELECT jp.*, d.DepartmentName
                               FROM [HR].[JobPostings] jp
                               INNER JOIN [HR].[Departments] d ON jp.DepartmentID = d.DepartmentID
                               WHERE jp.JobID=@Id";

                    return await conn.QueryFirstOrDefaultAsync<JobPosting>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving Job Posting details", ex);
            }
        }

        public async Task<bool> CreateJobPostingAsync(JobPosting job)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"INSERT INTO [HR].[JobPostings]
                                (Title, DepartmentID, Description, PostedDate, ExpiredDate, Status)
                               VALUES (@Title, @DepartmentID, @Description, @PostedDate, @ExpiredDate, @Status)";

                    int rows = await conn.ExecuteAsync(sql, job);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating Job Posting", ex);
            }
        }

        public async Task<bool> UpdateJobPostingAsync(JobPosting job)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"UPDATE [HR].[JobPostings]
                               SET Title=@Title, DepartmentID=@DepartmentID,
                                   Description=@Description, ExpiredDate=@ExpiredDate, Status=@Status
                               WHERE JobID=@JobID";

                    int rows = await conn.ExecuteAsync(sql, job);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating Job Posting", ex);
            }
        }

        public async Task<bool> DeleteJobPostingAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"DELETE FROM [HR].[JobPostings] WHERE JobID=@Id";

                    int rows = await conn.ExecuteAsync(sql, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting Job Posting", ex);
            }
        }

        #endregion

        #region Applicants


        // ------------------- Applicants Section --------------------

        public async Task<IEnumerable<Applicant>> GetAllApplicantsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"
                    SELECT a.*, 
                           jp.Title AS JobTitle
                    FROM [HR].[Applicants] a
                    LEFT JOIN [HR].[JobPostings] jp ON a.JobID = jp.JobID
                    ORDER BY a.ApplicantID DESC";

                    return await conn.QueryAsync<Applicant>(sql);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving applicant list", ex);
            }
        }

        public async Task<Applicant> GetApplicantByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"
                    SELECT a.*, 
                           jp.Title AS JobTitle
                    FROM [HR].[Applicants] a
                    LEFT JOIN [HR].[JobPostings] jp ON a.JobID = jp.JobID
                    WHERE a.ApplicantID = @Id";

                    return await conn.QueryFirstOrDefaultAsync<Applicant>(sql, new { Id = id });
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error retrieving applicant details", ex);
            }
        }

        public async Task<bool> CreateApplicantAsync(Applicant applicant)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"INSERT INTO [HR].[Applicants]
                               (JobID, ApplicantName, Email, Phone, ResumePath, Status)
                               VALUES (@JobID, @ApplicantName, @Email, @Phone, @ResumePath, @Status)";

                    int rows = await conn.ExecuteAsync(sql, applicant);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error creating applicant", ex);
            }
        }

        public async Task<bool> UpdateApplicantAsync(Applicant applicant)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"UPDATE [HR].[Applicants]
                               SET JobID=@JobID, ApplicantName=@ApplicantName, Email=@Email,
                                   Phone=@Phone, ResumePath=@ResumePath, Status=@Status
                               WHERE ApplicantID=@ApplicantID";

                    int rows = await conn.ExecuteAsync(sql, applicant);
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error updating applicant", ex);
            }
        }

        public async Task<bool> DeleteApplicantAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string sql = @"DELETE FROM [HR].[Applicants] WHERE ApplicantID=@Id";

                    int rows = await conn.ExecuteAsync(sql, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error deleting applicant", ex);
            }
        }

        #endregion

        #region LeaveType

        public async Task<IEnumerable<LeaveType>> GetAllLeaveTypesAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"SELECT LeaveTypeID, LeaveTypeName, MaxDaysPerYear, IsPaid
                                 FROM HR.LeaveTypes";

                    return await conn.QueryAsync<LeaveType>(query);
                }
            }
            catch (Exception)
            {
                return new List<LeaveType>();
            }
        }

        public async Task<LeaveType> GetLeaveTypeByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"SELECT LeaveTypeID, LeaveTypeName, MaxDaysPerYear, IsPaid
                                 FROM HR.LeaveTypes WHERE LeaveTypeID = @Id";

                    return await conn.QueryFirstOrDefaultAsync<LeaveType>(query, new { Id = id });
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<bool> CreateLeaveTypeAsync(LeaveType leaveType)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"INSERT INTO HR.LeaveTypes(LeaveTypeName, MaxDaysPerYear, IsPaid)
                                 VALUES(@LeaveTypeName, @MaxDaysPerYear, @IsPaid)";

                    int rows = await conn.ExecuteAsync(query, leaveType);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> UpdateLeaveTypeAsync(LeaveType leaveType)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"UPDATE HR.LeaveTypes
                                 SET LeaveTypeName = @LeaveTypeName,
                                     MaxDaysPerYear = @MaxDaysPerYear,
                                     IsPaid = @IsPaid
                                 WHERE LeaveTypeID = @LeaveTypeID";

                    int rows = await conn.ExecuteAsync(query, leaveType);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> DeleteLeaveTypeAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"DELETE FROM HR.LeaveTypes WHERE LeaveTypeID = @Id";

                    int rows = await conn.ExecuteAsync(query, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        #endregion

        #region Holidays
        public async Task<IEnumerable<Holiday>> GetAllHolidaysAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"SELECT HolidayID, HolidayName, HolidayDate, Description
                                 FROM HR.Holidays";

                    return await conn.QueryAsync<Holiday>(query);
                }
            }
            catch (Exception)
            {
                return new List<Holiday>();
            }
        }

        public async Task<Holiday> GetHolidayByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"SELECT HolidayID, HolidayName, HolidayDate, Description
                                 FROM HR.Holidays WHERE HolidayID = @Id";

                    return await conn.QueryFirstOrDefaultAsync<Holiday>(query, new { Id = id });
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<bool> CreateHolidayAsync(Holiday holiday)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"INSERT INTO HR.Holidays(HolidayName, HolidayDate, Description)
                                 VALUES(@HolidayName, @HolidayDate, @Description)";

                    int rows = await conn.ExecuteAsync(query, holiday);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> UpdateHolidayAsync(Holiday holiday)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"UPDATE HR.Holidays
                                 SET HolidayName = @HolidayName,
                                     HolidayDate = @HolidayDate,
                                     Description = @Description
                                 WHERE HolidayID = @HolidayID";

                    int rows = await conn.ExecuteAsync(query, holiday);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> DeleteHolidayAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"DELETE FROM HR.Holidays WHERE HolidayID = @Id";

                    int rows = await conn.ExecuteAsync(query, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        #endregion


        #region Interviews

        public async Task<IEnumerable<Interview>> GetAllInterviewsAsync()
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"
                    SELECT 
                        I.InterviewID,
                        I.ApplicantID,
                        I.ScheduledDate,
                        I.InterviewerID,
                        I.Remarks,
                        I.Result,
                        A.ApplicantName,
                        LTRIM(RTRIM(ISNULL(E.FirstName, '') + ' ' + ISNULL(E.LastName, ''))) AS InterviewerName
                    FROM HR.Interviews I
                    LEFT JOIN HR.Applicants A ON I.ApplicantID = A.ApplicantID
                    LEFT JOIN HR.Employees E ON I.InterviewerID = E.EmployeeID
                    ORDER BY I.InterviewID DESC";

                    return await conn.QueryAsync<Interview>(query);
                }
            }
            catch (Exception)
            {
                return new List<Interview>();
            }
        }

        public async Task<Interview> GetInterviewByIdAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"
                    SELECT 
                        I.InterviewID,
                        I.ApplicantID,
                        I.ScheduledDate,
                        I.InterviewerID,
                        I.Remarks,
                        I.Result,
                        A.ApplicantName,
                        LTRIM(RTRIM(ISNULL(E.FirstName, '') + ' ' + ISNULL(E.LastName, ''))) AS InterviewerName
                    FROM HR.Interviews I
                    LEFT JOIN HR.Applicants A ON I.ApplicantID = A.ApplicantID
                    LEFT JOIN HR.Employees E ON I.InterviewerID = E.EmployeeID
                    WHERE I.InterviewID = @Id";

                    return await conn.QueryFirstOrDefaultAsync<Interview>(query, new { Id = id });
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<bool> CreateInterviewAsync(Interview interview)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"
                    INSERT INTO HR.Interviews 
                    (ApplicantID, ScheduledDate, InterviewerID, Remarks, Result)
                    VALUES (@ApplicantID, @ScheduledDate, @InterviewerID, @Remarks, @Result)";

                    int rows = await conn.ExecuteAsync(query, interview);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> UpdateInterviewAsync(Interview interview)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = @"
                    UPDATE HR.Interviews 
                    SET ApplicantID = @ApplicantID,
                        ScheduledDate = @ScheduledDate,
                        InterviewerID = @InterviewerID,
                        Remarks = @Remarks,
                        Result = @Result
                    WHERE InterviewID = @InterviewID";

                    int rows = await conn.ExecuteAsync(query, interview);
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<bool> DeleteInterviewAsync(int id)
        {
            try
            {
                using (var conn = CreateConnection())
                {
                    string query = "DELETE FROM HR.Interviews WHERE InterviewID = @Id";

                    int rows = await conn.ExecuteAsync(query, new { Id = id });
                    return rows > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        #endregion


        #region new payroll
        //public async Task<Employee> GetEmployeeByIdAsync(int id)
        //{
        //    const string sql = @"
        //        SELECT e.*, 
        //               d.DepartmentName,
        //               des.DesignationName,
        //               l.LocationName,
        //               CONCAT(e.FirstName, ' ', e.LastName) AS FullName
        //        FROM [hr].[Employees] e
        //        LEFT JOIN [hr].[Departments] d ON e.DepartmentID = d.DepartmentID
        //        LEFT JOIN [hr].[Designations] des ON e.DesignationID = des.DesignationID
        //        LEFT JOIN [hr].[Locations] l ON e.LocationID = l.LocationID
        //        WHERE e.EmployeeID = @Id AND e.IsActive = 1";

        //    using (var connection = CreateConnection())
        //    {
        //        return await connection.QueryFirstOrDefaultAsync<Employee>(sql, new { Id = id });
        //    }
        //}

        public async Task<IEnumerable<Employee>> GetActiveEmployeesAsync()
        {
            const string sql = @"
                SELECT e.*, 
                       d.DepartmentName,
                       des.DesignationName,
                       l.LocationName,
                       CONCAT(e.FirstName, ' ', e.LastName) AS FullName
                FROM [hr].[Employees] e
                LEFT JOIN [hr].[Departments] d ON e.DepartmentID = d.DepartmentID
                LEFT JOIN [hr].[Designations] des ON e.DesignationID = des.DesignationID
                LEFT JOIN [hr].[Locations] l ON e.LocationID = l.LocationID
                WHERE e.IsActive = 1
                ORDER BY e.FirstName, e.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Employee>(sql);
            }
        }

        public async Task<IEnumerable<Employee>> GetEmployeesByIdsAsync(List<int> employeeIds)
        {
            if (employeeIds == null || !employeeIds.Any())
                return new List<Employee>();

            const string sql = @"
                SELECT e.*, 
                       d.DepartmentName,
                       des.DesignationName,
                       l.LocationName,
                       CONCAT(e.FirstName, ' ', e.LastName) AS FullName
                FROM [hr].[Employees] e
                LEFT JOIN [hr].[Departments] d ON e.DepartmentID = d.DepartmentID
                LEFT JOIN [hr].[Designations] des ON e.DesignationID = des.DesignationID
                LEFT JOIN [hr].[Locations] l ON e.LocationID = l.LocationID
                WHERE e.EmployeeID IN @EmployeeIds AND e.IsActive = 1
                ORDER BY e.FirstName, e.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Employee>(sql, new { EmployeeIds = employeeIds });
            }
        }

        public async Task<IEnumerable<Employee>> GetEmployeesByDepartmentAsync(int departmentId)
        {
            const string sql = @"
                SELECT e.*, 
                       d.DepartmentName,
                       des.DesignationName,
                       l.LocationName,
                       CONCAT(e.FirstName, ' ', e.LastName) AS FullName
                FROM [hr].[Employees] e
                LEFT JOIN [hr].[Departments] d ON e.DepartmentID = d.DepartmentID
                LEFT JOIN [hr].[Designations] des ON e.DesignationID = des.DesignationID
                LEFT JOIN [hr].[Locations] l ON e.LocationID = l.LocationID
                WHERE e.DepartmentID = @DepartmentId AND e.IsActive = 1
                ORDER BY e.FirstName, e.LastName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Employee>(sql, new { DepartmentId = departmentId });
            }
        }

        public async Task<IEnumerable<Department>> GetDepartmentsAsync()
        {
            const string sql = @"
                SELECT * FROM [hr].[Departments]
                WHERE IsActive = 1
                ORDER BY DepartmentName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Department>(sql);
            }
        }

        //public async Task<Department> GetDepartmentByIdAsync(int id)
        //{
        //    const string sql = @"
        //        SELECT * FROM [hr].[Departments]
        //        WHERE DepartmentID = @Id AND IsActive = 1";

        //    using (var connection = CreateConnection())
        //    {
        //        return await connection.QueryFirstOrDefaultAsync<Department>(sql, new { Id = id });
        //    }
        //}

        public async Task<IEnumerable<Designation>> GetDesignationsAsync()
        {
            const string sql = @"
                SELECT d.*, 
                       dept.DepartmentName
                FROM [hr].[Designations] d
                LEFT JOIN [hr].[Departments] dept ON d.DepartmentID = dept.DepartmentID
                WHERE d.IsActive = 1
                ORDER BY d.DesignationName";

            using (var connection = CreateConnection())
            {
                return await connection.QueryAsync<Designation>(sql);
            }
        }
        #endregion
    }
}
