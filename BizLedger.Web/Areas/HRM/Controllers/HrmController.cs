using System.Security.Claims;
using DBLayer.Connection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using NpgsqlTypes;
using BizLedger.Web.Areas.HRM.Models;
using BizLedger.Web.Services;
using BizLayer.AppModel;
using BizLayer.Interfaces;

namespace BizLedger.Web.Areas.HRM.Controllers;

[Area("HRM")]
[Authorize]
public sealed class HrmController : Controller
{
    private readonly ConnectionFactory _factory;
    private readonly IBranchContextService _branchContextService;

    public HrmController(ConnectionFactory factory, IBranchContextService branchContextService)
    {
        _factory = factory;
        _branchContextService = branchContextService;
    }

    [HttpGet("/HRM/Department/Index")]
    [RequireMenuAccess("hrm-department", MenuAccessOperation.View)]
    public async Task<IActionResult> Department()
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        return View("Department", await LoadDepartmentPageAsync(companyId, new HrmDepartmentModel()));
    }

    [HttpPost("/HRM/Department/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-department", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveDepartment(HrmDepartmentModel model)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        if (!ModelState.IsValid)
        {
            return View("Department", await LoadDepartmentPageAsync(companyId, model));
        }

        try
        {
            await using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            var sql = model.Id > 0
                ? """
                  UPDATE tbl_department_master
                     SET department_name=@name,is_active=@active
                   WHERE company_id=@companyId AND department_id=@id
                  """
                : """
                  INSERT INTO tbl_department_master(company_id,department_name,is_active)
                  VALUES(@companyId,@name,@active)
                  """;
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("name", model.DepartmentName.Trim());
            command.Parameters.AddWithValue("active", model.IsActive);
            if (model.Id > 0) command.Parameters.AddWithValue("id", model.Id);
            await command.ExecuteNonQueryAsync();
            TempData["StatusMessage"] = "Department saved.";
            return Redirect("/HRM/Department/Index");
        }
        catch (PostgresException ex)
        {
            ModelState.AddModelError(nameof(model.DepartmentName), ex.MessageText);
            return View("Department", await LoadDepartmentPageAsync(companyId, model));
        }
    }

    [HttpPost("/HRM/Department/Deactivate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-department", MenuAccessOperation.Delete)]
    public async Task<IActionResult> DeactivateDepartment(int id)
    {
        if (!TryIdentity(out var companyId, out _)) return Forbid();
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE tbl_department_master SET is_active=FALSE
             WHERE company_id=@companyId AND department_id=@id
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
        TempData["StatusMessage"] = "Department marked inactive.";
        return Redirect("/HRM/Department/Index");
    }

    [HttpGet("/HRM/Employee/Index")]
    [RequireMenuAccess("hrm-employee", MenuAccessOperation.View)]
    public async Task<IActionResult> Employee(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        var model = new HrmEmployeeModel
        {
            BCode = branchContext.BCode,
            BranchId = branchContext.BranchId
        };
        return View("Employee", await LoadEmployeePageAsync(companyId, model, branchContext));
    }

    [HttpGet("/HRM/Employee/Edit/{id:int}")]
    [RequireMenuAccess("hrm-employee", MenuAccessOperation.Update)]
    public async Task<IActionResult> EditEmployee(int id, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT employee_id,employee_code,full_name,father_name,date_of_birth,gender,
                   mobile_no,email,address,joining_date,department_id,designation_id,branch_id,
                   icard_no,bank_name,bank_account_no,ifsc_code,is_active
              FROM tbl_employee_master
              WHERE company_id=@companyId AND employee_id=@id
                AND (CAST(@branchId AS integer) IS NULL OR branch_id=@branchId)
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("branchId", (object?)branchContext.BranchId ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return NotFound();
        var model = new HrmEmployeeModel
        {
            Id = reader.GetInt32(0),
            EmployeeCode = reader.GetString(1),
            FullName = reader.GetString(2),
            FatherName = reader.IsDBNull(3) ? null : reader.GetString(3),
            DateOfBirth = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
            Gender = reader.IsDBNull(5) ? null : reader.GetString(5),
            MobileNo = reader.IsDBNull(6) ? null : reader.GetString(6),
            Email = reader.IsDBNull(7) ? null : reader.GetString(7),
            Address = reader.IsDBNull(8) ? null : reader.GetString(8),
            JoiningDate = reader.GetDateTime(9),
            DepartmentId = reader.GetInt32(10),
            DesignationId = reader.IsDBNull(11) ? null : reader.GetInt32(11),
            BranchId = reader.IsDBNull(12) ? null : reader.GetInt32(12),
            ICardNo = reader.IsDBNull(13) ? null : reader.GetString(13),
            BankName = reader.IsDBNull(14) ? null : reader.GetString(14),
            BankAccountNo = reader.IsDBNull(15) ? null : reader.GetString(15),
            IfscCode = reader.IsDBNull(16) ? null : reader.GetString(16),
            IsActive = reader.GetBoolean(17)
        };
        await reader.DisposeAsync();
        var selectedBranchCode = branchContext.Branches
            .FirstOrDefault(branch => branch.Id == model.BranchId)?.BCode;
        if (selectedBranchCode is not null)
        {
            branchContext = await GetBranchContextAsync(companyId, userId, selectedBranchCode);
        }
        model.BCode = branchContext.BCode;
        ViewBag.BranchContext = branchContext;
        return View("Employee", await LoadEmployeePageAsync(companyId, model, branchContext));
    }

    [HttpPost("/HRM/Employee/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-employee", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveEmployee(HrmEmployeeModel model)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await GetBranchContextAsync(companyId, userId, model.BCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(nameof(model.BCode), "Select one branch for this employee.");
        }
        model.BCode = branchContext.BCode;
        model.BranchId = branchContext.BranchId;
        if (!ModelState.IsValid)
        {
            ViewBag.BranchContext = branchContext;
            return View("Employee", await LoadEmployeePageAsync(companyId, model, branchContext));
        }

        try
        {
            await using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            var sql = model.Id > 0
                ? """
                  UPDATE tbl_employee_master
                     SET employee_code=@code,full_name=@name,father_name=@father,
                         date_of_birth=@dob,gender=@gender,mobile_no=@mobile,email=@email,
                         address=@address,joining_date=@joining,department_id=@department,
                         designation_id=@designation,branch_id=@branch,icard_no=@icard,
                         bank_name=@bankName,bank_account_no=@accountNo,ifsc_code=@ifsc,
                         is_active=@active
                   WHERE company_id=@companyId AND employee_id=@id
                     AND (CAST(@branchId AS integer) IS NULL OR branch_id=@branchId)
                  """
                : """
                  INSERT INTO tbl_employee_master(
                      company_id,employee_code,full_name,father_name,date_of_birth,gender,
                      mobile_no,email,address,joining_date,department_id,designation_id,branch_id,
                      icard_no,bank_name,bank_account_no,ifsc_code,is_active)
                  VALUES(@companyId,@code,@name,@father,@dob,@gender,@mobile,@email,@address,
                         @joining,@department,@designation,@branch,@icard,@bankName,@accountNo,
                         @ifsc,@active)
                  """;
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("companyId", companyId);
            if (model.Id > 0)
            {
                command.Parameters.AddWithValue("branchId", (object?)branchContext.BranchId ?? DBNull.Value);
            }
            command.Parameters.AddWithValue("code", model.EmployeeCode.Trim());
            command.Parameters.AddWithValue("name", model.FullName.Trim());
            command.Parameters.AddWithValue("father", (object?)model.FatherName?.Trim() ?? DBNull.Value);
            command.Parameters.AddWithValue("dob", model.DateOfBirth?.Date is DateTime dob ? dob : DBNull.Value);
            command.Parameters.AddWithValue("gender", (object?)model.Gender ?? DBNull.Value);
            command.Parameters.AddWithValue("mobile", (object?)model.MobileNo ?? DBNull.Value);
            command.Parameters.AddWithValue("email", (object?)model.Email ?? DBNull.Value);
            command.Parameters.AddWithValue("address", (object?)model.Address ?? DBNull.Value);
            command.Parameters.AddWithValue("joining", model.JoiningDate.Date);
            command.Parameters.AddWithValue("department", model.DepartmentId);
            command.Parameters.AddWithValue("designation", (object?)model.DesignationId ?? DBNull.Value);
            command.Parameters.AddWithValue("branch", (object?)model.BranchId ?? DBNull.Value);
            command.Parameters.AddWithValue("icard", (object?)model.ICardNo ?? DBNull.Value);
            command.Parameters.AddWithValue("bankName", (object?)model.BankName ?? DBNull.Value);
            command.Parameters.AddWithValue("accountNo", (object?)model.BankAccountNo ?? DBNull.Value);
            command.Parameters.AddWithValue("ifsc", (object?)model.IfscCode ?? DBNull.Value);
            command.Parameters.AddWithValue("active", model.IsActive);
            if (model.Id > 0) command.Parameters.AddWithValue("id", model.Id);
            if (await command.ExecuteNonQueryAsync() == 0)
            {
                return NotFound();
            }
            TempData["StatusMessage"] = "Employee saved.";
            return RedirectToAction(nameof(Employee), new { bCode = branchContext.BCode });
        }
        catch (PostgresException ex)
        {
            var field = ex.SqlState == PostgresErrorCodes.UniqueViolation
                ? nameof(model.EmployeeCode)
                : string.Empty;
            ModelState.AddModelError(field, ex.MessageText);
            ViewBag.BranchContext = branchContext;
            return View("Employee", await LoadEmployeePageAsync(companyId, model, branchContext));
        }
    }

    [HttpPost("/HRM/Employee/Deactivate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-employee", MenuAccessOperation.Delete)]
    public async Task<IActionResult> DeactivateEmployee(int id, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        BranchContextInfo branchContext;
        try
        {
            branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        if (branchContext.BCode is null) return BadRequest("Select one branch.");
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE tbl_employee_master SET is_active=FALSE
             WHERE company_id=@companyId AND employee_id=@id
               AND branch_id=@branchId
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("branchId", branchContext.BranchId!.Value);
        if (await command.ExecuteNonQueryAsync() == 0) return NotFound();
        TempData["StatusMessage"] = "Employee marked inactive.";
        return RedirectToAction(nameof(Employee), new { bCode = branchContext.BCode });
    }

    [HttpGet("/HRM/Salary/Index")]
    [RequireMenuAccess("hrm-salary", MenuAccessOperation.View)]
    public async Task<IActionResult> Salary(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        return View("Salary", await LoadSalaryPageAsync(companyId, new HrmSalaryModel(), branchContext));
    }

    [HttpGet("/HRM/Salary/Edit/{id:long}")]
    [RequireMenuAccess("hrm-salary", MenuAccessOperation.Update)]
    public async Task<IActionResult> EditSalary(long id, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT salary_id,employee_id,effective_from,basic_salary,hra,allowance,deduction,bcode
              FROM tbl_employee_salary
             WHERE company_id=@companyId AND salary_id=@id
               AND (CAST(@bcode AS varchar) IS NULL OR bcode=@bcode)
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return NotFound();
        var model = new HrmSalaryModel
        {
            Id = reader.GetInt64(0),
            EmployeeId = reader.GetInt32(1),
            EffectiveFrom = reader.GetDateTime(2),
            BasicSalary = reader.GetDecimal(3),
            Hra = reader.GetDecimal(4),
            Allowance = reader.GetDecimal(5),
            Deduction = reader.GetDecimal(6)
        };
        if (branchContext.BCode is null && !reader.IsDBNull(7))
        {
            branchContext = await GetBranchContextAsync(companyId, userId, reader.GetString(7));
        }
        await reader.DisposeAsync();
        return View("Salary", await LoadSalaryPageAsync(companyId, model, branchContext));
    }

    [HttpPost("/HRM/Salary/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-salary", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveSalary(HrmSalaryModel model, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(string.Empty, "Select one branch before saving a salary structure.");
        }
        var gross = model.BasicSalary + model.Hra + model.Allowance;
        if (model.Deduction > gross)
        {
            ModelState.AddModelError(nameof(model.Deduction), "Deduction cannot exceed gross salary.");
        }
        if (branchContext.BranchId.HasValue &&
            !await EmployeeBelongsToBranchAsync(companyId, model.EmployeeId, branchContext.BranchId.Value))
        {
            ModelState.AddModelError(nameof(model.EmployeeId), "Select an employee assigned to this branch.");
        }
        if (!ModelState.IsValid)
        {
            return View("Salary", await LoadSalaryPageAsync(companyId, model, branchContext));
        }

        try
        {
            await using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await SetAuditUserAsync(connection, transaction, userId, branchContext.BCode);
            var sql = model.Id > 0
                ? """
                  UPDATE tbl_employee_salary
                     SET employee_id=@employeeId,effective_from=@effective,basic_salary=@basic,
                         hra=@hra,allowance=@allowance,deduction=@deduction,gross_salary=@gross
                   WHERE company_id=@companyId AND salary_id=@id AND bcode=@bcode
                  """
                : """
                  INSERT INTO tbl_employee_salary(
                      company_id,bcode,employee_id,effective_from,basic_salary,hra,allowance,deduction,
                      gross_salary,created_by)
                  VALUES(@companyId,@bcode,@employeeId,@effective,@basic,@hra,@allowance,@deduction,
                         @gross,@userId)
                  """;
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("bcode", branchContext.BCode!);
            command.Parameters.AddWithValue("employeeId", model.EmployeeId);
            command.Parameters.AddWithValue("effective", model.EffectiveFrom.Date);
            command.Parameters.AddWithValue("basic", model.BasicSalary);
            command.Parameters.AddWithValue("hra", model.Hra);
            command.Parameters.AddWithValue("allowance", model.Allowance);
            command.Parameters.AddWithValue("deduction", model.Deduction);
            command.Parameters.AddWithValue("gross", gross);
            if (model.Id > 0) command.Parameters.AddWithValue("id", model.Id);
            else command.Parameters.AddWithValue("userId", userId);
            if (await command.ExecuteNonQueryAsync() == 0 && model.Id > 0)
            {
                throw new InvalidOperationException("The selected salary structure does not belong to this branch.");
            }
            await transaction.CommitAsync();
            TempData["StatusMessage"] = "Salary structure saved.";
            return RedirectToAction(nameof(Salary), new { bCode = branchContext.BCode });
        }
        catch (PostgresException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageText);
            return View("Salary", await LoadSalaryPageAsync(companyId, model, branchContext));
        }
    }

    [HttpGet("/HRM/Attendance/Punches")]
    [RequireMenuAccess("hrm-punch", MenuAccessOperation.View)]
    public async Task<IActionResult> Punches(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        return View("Punches", await LoadPunchPageAsync(companyId, new HrmPunchModel(), branchContext));
    }

    [HttpPost("/HRM/Attendance/Punches/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-punch", MenuAccessOperation.Add)]
    public async Task<IActionResult> SavePunch(HrmPunchModel model, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(string.Empty, "Select one branch before saving an attendance punch.");
        }
        else if (branchContext.BranchId.HasValue &&
                 !await EmployeeBelongsToBranchAsync(companyId, model.EmployeeId, branchContext.BranchId.Value))
        {
            ModelState.AddModelError(nameof(model.EmployeeId), "Select an employee assigned to this branch.");
        }
        if (!ModelState.IsValid)
        {
            return View("Punches", await LoadPunchPageAsync(companyId, model, branchContext));
        }

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetAuditUserAsync(connection, transaction, userId, branchContext.BCode);
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_attendance_punch(
                company_id,employee_id,punch_date,punch_time,punch_type,source,created_by)
            VALUES(@companyId,@employeeId,@date,@time,@type,@source,@userId)
            """, connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("employeeId", model.EmployeeId);
        command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = model.PunchDate.Date });
        command.Parameters.Add(new NpgsqlParameter("time", NpgsqlDbType.Time) { Value = model.PunchTime });
        command.Parameters.AddWithValue("type", model.PunchType);
        command.Parameters.AddWithValue("source", (object?)model.Source ?? DBNull.Value);
        command.Parameters.AddWithValue("userId", userId);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        TempData["StatusMessage"] = "Attendance punch saved.";
        return RedirectToAction(nameof(Punches), new { bCode = branchContext.BCode });
    }

    [HttpGet("/HRM/Attendance/Index")]
    [RequireMenuAccess("hrm-attendance", MenuAccessOperation.View)]
    public async Task<IActionResult> Attendance(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        return View("Attendance", await LoadAttendancePageAsync(companyId, new HrmAttendanceModel(), branchContext));
    }

    [HttpPost("/HRM/Attendance/Save")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-attendance", MenuAccessOperation.AddOrUpdate)]
    public async Task<IActionResult> SaveAttendance(HrmAttendanceModel model, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(string.Empty, "Select one branch before saving attendance.");
        }
        else if (branchContext.BranchId.HasValue &&
                 !await EmployeeBelongsToBranchAsync(companyId, model.EmployeeId, branchContext.BranchId.Value))
        {
            ModelState.AddModelError(nameof(model.EmployeeId), "Select an employee assigned to this branch.");
        }
        if (model.InTime.HasValue && model.OutTime.HasValue && model.OutTime < model.InTime)
        {
            ModelState.AddModelError(nameof(model.OutTime), "Out time must not be earlier than in time.");
        }
        if (!ModelState.IsValid)
        {
            return View("Attendance", await LoadAttendancePageAsync(companyId, model, branchContext));
        }

        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await SetAuditUserAsync(connection, transaction, userId, branchContext.BCode);
        await using var command = new NpgsqlCommand("""
            INSERT INTO tbl_attendance_daily(
                company_id,employee_id,att_date,status,in_time,out_time,worked_minutes,remarks,created_by)
            VALUES(@companyId,@employeeId,@date,@status,@inTime,@outTime,@worked,@remarks,@userId)
            ON CONFLICT(employee_id,att_date) DO UPDATE
               SET status=EXCLUDED.status,in_time=EXCLUDED.in_time,out_time=EXCLUDED.out_time,
                   worked_minutes=EXCLUDED.worked_minutes,remarks=EXCLUDED.remarks,created_by=EXCLUDED.created_by
             WHERE tbl_attendance_daily.company_id=@companyId
            """, connection, transaction);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("employeeId", model.EmployeeId);
        command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = model.AttDate.Date });
        command.Parameters.AddWithValue("status", model.Status);
        command.Parameters.Add(new NpgsqlParameter("inTime", NpgsqlDbType.Time)
        {
            Value = (object?)model.InTime ?? DBNull.Value
        });
        command.Parameters.Add(new NpgsqlParameter("outTime", NpgsqlDbType.Time)
        {
            Value = (object?)model.OutTime ?? DBNull.Value
        });
        command.Parameters.AddWithValue("worked", model.WorkedMinutes);
        command.Parameters.AddWithValue("remarks", (object?)model.Remarks ?? DBNull.Value);
        command.Parameters.AddWithValue("userId", userId);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        TempData["StatusMessage"] = "Attendance saved.";
        return RedirectToAction(nameof(Attendance), new { bCode = branchContext.BCode });
    }

    [HttpGet("/HRM/Salary/Generate")]
    [RequireMenuAccess("hrm-salary-generate", MenuAccessOperation.View)]
    public async Task<IActionResult> Generate([FromQuery] DateTime? month, string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        var model = new HrmSalaryGenerateModel
        {
            Month = month.HasValue ? new DateTime(month.Value.Year, month.Value.Month, 1) : new(DateTime.Today.Year, DateTime.Today.Month, 1)
        };
        return View("Generate", await LoadSalaryGeneratePageAsync(companyId, model, branchContext));
    }

    [HttpPost("/HRM/Salary/Generate")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-salary-generate", MenuAccessOperation.Add)]
    public async Task<IActionResult> GenerateSalary(HrmSalaryGenerateModel model, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(string.Empty, "Select one branch before generating salary.");
        }
        model.Month = new DateTime(model.Month.Year, model.Month.Month, 1);
        if (!ModelState.IsValid)
        {
            return View("Generate", await LoadSalaryGeneratePageAsync(companyId, model, branchContext));
        }

        try
        {
            await using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "CALL usp_salary_generate(@companyId,@userId,@month,@bcode)", connection);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.Add(new NpgsqlParameter("month", NpgsqlDbType.Date) { Value = model.Month.Date });
            command.Parameters.AddWithValue("bcode", branchContext.BCode!);
            await command.ExecuteNonQueryAsync();
            model.Message = "Salary slips generated.";
        }
        catch (PostgresException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageText);
        }

        return View("Generate", await LoadSalaryGeneratePageAsync(companyId, model, branchContext));
    }

    [HttpGet("/HRM/Salary/Payments")]
    [RequireMenuAccess("hrm-salary-payment", MenuAccessOperation.View)]
    public async Task<IActionResult> Payments(string? bCode = null)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        return View("Payments", await LoadSalaryPaymentPageAsync(companyId, new HrmSalaryPaymentModel(), branchContext));
    }

    [HttpPost("/HRM/Salary/Payments")]
    [ValidateAntiForgeryToken]
    [RequireMenuAccess("hrm-salary-payment", MenuAccessOperation.Add)]
    public async Task<IActionResult> PostSalaryPayment(HrmSalaryPaymentModel model, string? bCode)
    {
        if (!TryIdentity(out var companyId, out var userId)) return Forbid();
        var branchContext = await GetBranchContextAsync(companyId, userId, bCode);
        if (branchContext.BCode is null)
        {
            ModelState.AddModelError(string.Empty, "Select one branch before posting salary payment.");
        }
        if (!ModelState.IsValid)
        {
            return View("Payments", await LoadSalaryPaymentPageAsync(companyId, model, branchContext));
        }

        try
        {
            await using var connection = _factory.CreateConnection();
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                CALL usp_salary_payment_post(
                    p_voucher_id=>@voucherId,p_company_id=>@companyId,p_user_id=>@userId,
                    p_slip_id=>@slipId,p_payment_date=>@paymentDate,
                    p_payment_mode_id=>@paymentModeId,p_bank_account_id=>@bankAccountId,
                    p_bcode=>@bcode)
                """, connection);
            var voucherId = new NpgsqlParameter<long>("voucherId", NpgsqlDbType.Bigint)
            {
                Direction = System.Data.ParameterDirection.InputOutput,
                TypedValue = 0L
            };
            command.Parameters.Add(voucherId);
            command.Parameters.AddWithValue("companyId", companyId);
            command.Parameters.AddWithValue("userId", userId);
            command.Parameters.Add(new NpgsqlParameter("slipId", NpgsqlDbType.Bigint) { Value = model.SlipId });
            command.Parameters.Add(new NpgsqlParameter("paymentDate", NpgsqlDbType.Date) { Value = model.PaymentDate.Date });
            command.Parameters.AddWithValue("paymentModeId", model.PaymentModeId);
            command.Parameters.AddWithValue("bcode", branchContext.BCode!);
            command.Parameters.Add(new NpgsqlParameter("bankAccountId", NpgsqlDbType.Integer)
            {
                Value = (object?)model.BankAccountId ?? DBNull.Value
            });
            await command.ExecuteNonQueryAsync();
            TempData["StatusMessage"] = $"Salary payment posted as voucher {voucherId.Value}.";
            return RedirectToAction(nameof(Payments), new { bCode = branchContext.BCode });
        }
        catch (PostgresException ex)
        {
            ModelState.AddModelError(string.Empty, ex.MessageText);
            return View("Payments", await LoadSalaryPaymentPageAsync(companyId, model, branchContext));
        }
    }

    private async Task<HrmDepartmentModel> LoadDepartmentPageAsync(int companyId, HrmDepartmentModel model)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT department_id,department_name,is_active
              FROM tbl_department_master WHERE company_id=@companyId
             ORDER BY department_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        var rows = new List<HrmDepartmentRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetBoolean(2)));
        }
        model.Departments = rows;
        return model;
    }

    private async Task<HrmEmployeeModel> LoadEmployeePageAsync(
        int companyId, HrmEmployeeModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        model.Departments = await ReadOptionsAsync(connection, """
            SELECT department_id,department_name FROM tbl_department_master
             WHERE company_id=@companyId AND is_active ORDER BY department_name
            """, companyId);
        model.Designations = await ReadOptionsAsync(connection, """
            SELECT designation_id,designation_name FROM tbl_designation_master
             WHERE company_id=@companyId AND is_active ORDER BY designation_name
            """, companyId);
        await using var command = new NpgsqlCommand("""
            SELECT e.employee_id,e.employee_code,e.full_name,d.department_name,
                   g.designation_name,e.mobile_no,e.joining_date,e.is_active
              FROM tbl_employee_master e
              JOIN tbl_department_master d
                ON d.company_id=e.company_id AND d.department_id=e.department_id
              LEFT JOIN tbl_designation_master g
                ON g.company_id=e.company_id AND g.designation_id=e.designation_id
              WHERE e.company_id=@companyId
                AND (CAST(@branchId AS integer) IS NULL OR e.branch_id=@branchId)
             ORDER BY e.full_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("branchId", (object?)branchContext.BranchId ?? DBNull.Value);
        var rows = new List<HrmEmployeeRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetDateTime(6),
                reader.GetBoolean(7)));
        }
        model.Employees = rows;
        return model;
    }

    private async Task<HrmSalaryModel> LoadSalaryPageAsync(
        int companyId, HrmSalaryModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        model.Employees = await ReadOptionsAsync(connection, """
            SELECT employee_id,employee_code || ' - ' || full_name
              FROM tbl_employee_master WHERE company_id=@companyId AND is_active
               AND (CAST(@branchId AS integer) IS NULL OR branch_id=@branchId)
             ORDER BY full_name
            """, companyId, branchContext.BranchId);
        await using var command = new NpgsqlCommand("""
            SELECT s.salary_id,e.employee_code,e.full_name,s.effective_from,s.basic_salary,
                   s.hra,s.allowance,s.deduction,s.gross_salary
              FROM tbl_employee_salary s
              JOIN tbl_employee_master e
                ON e.company_id=s.company_id AND e.employee_id=s.employee_id
             WHERE s.company_id=@companyId AND (CAST(@bcode AS varchar) IS NULL OR s.bcode=@bcode)
             ORDER BY s.effective_from DESC,e.full_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
        var rows = new List<HrmSalaryRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetDateTime(3), reader.GetDecimal(4), reader.GetDecimal(5),
                reader.GetDecimal(6), reader.GetDecimal(7), reader.GetDecimal(8)));
        }
        model.Salaries = rows;
        return model;
    }

    private async Task<HrmPunchModel> LoadPunchPageAsync(
        int companyId, HrmPunchModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        model.Employees = await ReadOptionsAsync(connection, """
            SELECT employee_id,employee_code || ' - ' || full_name
              FROM tbl_employee_master WHERE company_id=@companyId AND is_active
               AND (CAST(@branchId AS integer) IS NULL OR branch_id=@branchId)
             ORDER BY full_name
            """, companyId, branchContext.BranchId);
        await using var command = new NpgsqlCommand("""
            SELECT p.punch_id,e.employee_code,e.full_name,p.punch_date,p.punch_time,p.punch_type,p.source
              FROM tbl_attendance_punch p
              JOIN tbl_employee_master e
                ON e.company_id=p.company_id AND e.employee_id=p.employee_id
             WHERE p.company_id=@companyId AND (CAST(@bcode AS varchar) IS NULL OR p.bcode=@bcode)
             ORDER BY p.punch_date DESC,p.punch_time DESC,p.punch_id DESC
             LIMIT 200
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
        var rows = new List<HrmPunchRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetDateTime(3), reader.GetTimeSpan(4), reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }
        model.Punches = rows;
        return model;
    }

    private async Task<HrmAttendanceModel> LoadAttendancePageAsync(
        int companyId, HrmAttendanceModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        model.Employees = await ReadOptionsAsync(connection, """
            SELECT employee_id,employee_code || ' - ' || full_name
              FROM tbl_employee_master WHERE company_id=@companyId AND is_active
               AND (CAST(@branchId AS integer) IS NULL OR branch_id=@branchId)
             ORDER BY full_name
            """, companyId, branchContext.BranchId);
        await using var command = new NpgsqlCommand("""
            SELECT a.attendance_id,a.employee_id,e.employee_code,e.full_name,a.att_date,a.status,
                   a.in_time,a.out_time,a.worked_minutes,a.remarks
              FROM tbl_attendance_daily a
              JOIN tbl_employee_master e
                ON e.company_id=a.company_id AND e.employee_id=a.employee_id
             WHERE a.company_id=@companyId AND (CAST(@bcode AS varchar) IS NULL OR a.bcode=@bcode)
             ORDER BY a.att_date DESC,e.full_name
             LIMIT 200
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
        var rows = new List<HrmAttendanceRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3),
                reader.GetDateTime(4), reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetTimeSpan(6),
                reader.IsDBNull(7) ? null : reader.GetTimeSpan(7),
                reader.GetInt32(8), reader.IsDBNull(9) ? null : reader.GetString(9)));
        }
        model.Attendance = rows;
        return model;
    }

    private async Task<HrmSalaryGenerateModel> LoadSalaryGeneratePageAsync(
        int companyId, HrmSalaryGenerateModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT s.slip_id,e.employee_code,e.full_name,s.period_month,s.days_present,
                   s.gross_salary,s.deductions,s.net_salary,s.status
              FROM tbl_salary_slip s
              JOIN tbl_employee_master e
                ON e.company_id=s.company_id AND e.employee_id=s.employee_id
             WHERE s.company_id=@companyId AND s.period_month=@month
               AND (CAST(@bcode AS varchar) IS NULL OR s.bcode=@bcode)
             ORDER BY e.full_name
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
        command.Parameters.Add(new NpgsqlParameter("month", NpgsqlDbType.Date)
        {
            Value = new DateTime(model.Month.Year, model.Month.Month, 1)
        });
        var rows = new List<HrmSalarySlipRow>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(ReadSalarySlip(reader));
        }
        model.Slips = rows;
        return model;
    }

    private async Task<HrmSalaryPaymentModel> LoadSalaryPaymentPageAsync(
        int companyId, HrmSalaryPaymentModel model, BranchContextInfo branchContext)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        model.PaymentModes = await ReadOptionsAsync(connection, """
            SELECT mode_id,mode_name FROM tbl_payment_mode
             WHERE company_id=@companyId AND is_active AND mode_type<>'CREDIT'
             ORDER BY display_order,mode_name
            """, companyId);
        model.Banks = await ReadOptionsAsync(connection, """
            SELECT account_id,bank_name || ' - ' || COALESCE(account_no,'')
              FROM acc_company_bank WHERE company_id=@companyId AND is_active
               AND (CAST(@bcode AS varchar) IS NULL OR bcode=@bcode)
             ORDER BY bank_name
            """, companyId, null, branchContext.BCode);
        await using (var slipsCommand = new NpgsqlCommand("""
            SELECT s.slip_id,e.employee_code,e.full_name,s.period_month,s.days_present,
                   s.gross_salary,s.deductions,s.net_salary,s.status
              FROM tbl_salary_slip s
              JOIN tbl_employee_master e
                ON e.company_id=s.company_id AND e.employee_id=s.employee_id
             WHERE s.company_id=@companyId AND s.status='GENERATED' AND s.net_salary>0
               AND (CAST(@bcode AS varchar) IS NULL OR s.bcode=@bcode)
             ORDER BY s.period_month DESC,e.full_name
            """, connection))
        {
            slipsCommand.Parameters.AddWithValue("companyId", companyId);
            slipsCommand.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
            var slips = new List<HrmSalarySlipRow>();
            await using var reader = await slipsCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync()) slips.Add(ReadSalarySlip(reader));
            model.UnpaidSlips = slips;
        }
        await using (var paymentsCommand = new NpgsqlCommand("""
            SELECT p.payment_id,p.slip_id,e.employee_code,e.full_name,s.period_month,
                   p.amount,p.payment_date,v.voucher_no
              FROM tbl_salary_payment p
              JOIN tbl_salary_slip s ON s.company_id=p.company_id AND s.slip_id=p.slip_id
              JOIN tbl_employee_master e ON e.company_id=s.company_id AND e.employee_id=s.employee_id
              JOIN tbl_voucher_master v ON v.company_id=p.company_id AND v.voucher_id=p.voucher_id
             WHERE p.company_id=@companyId AND (CAST(@bcode AS varchar) IS NULL OR p.bcode=@bcode)
             ORDER BY p.payment_date DESC,p.payment_id DESC
             LIMIT 200
            """, connection))
        {
            paymentsCommand.Parameters.AddWithValue("companyId", companyId);
            paymentsCommand.Parameters.AddWithValue("bcode", (object?)branchContext.BCode ?? DBNull.Value);
            var payments = new List<HrmSalaryPaymentRow>();
            await using var reader = await paymentsCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                payments.Add(new(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
                    reader.GetString(3), reader.GetDateTime(4), reader.GetDecimal(5),
                    reader.GetDateTime(6), reader.GetString(7)));
            }
            model.Payments = payments;
        }
        return model;
    }

    private static async Task<IReadOnlyList<HrmOption>> ReadOptionsAsync(
        NpgsqlConnection connection, string sql, int companyId,
        int? branchId = null, string? bCode = null)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        if (sql.Contains("@branchId", StringComparison.Ordinal))
        {
            command.Parameters.AddWithValue("branchId", (object?)branchId ?? DBNull.Value);
        }
        if (sql.Contains("@bcode", StringComparison.Ordinal))
        {
            command.Parameters.AddWithValue("bcode", (object?)bCode ?? DBNull.Value);
        }
        var options = new List<HrmOption>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            options.Add(new(reader.GetInt32(0), reader.GetString(1)));
        }
        return options;
    }

    private static HrmSalarySlipRow ReadSalarySlip(NpgsqlDataReader reader) =>
        new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
            reader.GetDateTime(3), reader.GetDecimal(4), reader.GetDecimal(5),
            reader.GetDecimal(6), reader.GetDecimal(7), reader.GetString(8));

    private bool TryIdentity(out int companyId, out int userId)
    {
        companyId = 0;
        userId = 0;
        return int.TryParse(User.FindFirstValue("companyId"), out companyId) &&
               int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }

    private async Task<BranchContextInfo> GetBranchContextAsync(
        int companyId, int userId, string? requestedBCode)
    {
        var branchContext = await _branchContextService.GetAsync(companyId, userId, requestedBCode);
        ViewBag.BranchContext = branchContext;
        return branchContext;
    }

    private async Task<bool> EmployeeBelongsToBranchAsync(int companyId, int employeeId, int branchId)
    {
        await using var connection = _factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM tbl_employee_master
                 WHERE company_id=@companyId AND employee_id=@employeeId AND branch_id=@branchId
            )
            """, connection);
        command.Parameters.AddWithValue("companyId", companyId);
        command.Parameters.AddWithValue("employeeId", employeeId);
        command.Parameters.AddWithValue("branchId", branchId);
        return (bool)(await command.ExecuteScalarAsync() ?? false);
    }

    private static async Task SetAuditUserAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId, string? bCode = null)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT set_config('app.user_id', @userId, true),
                   CASE WHEN CAST(@bcode AS varchar) IS NULL THEN NULL
                        ELSE set_config('app.branch_bcode', @bcode, true)
                   END
            """, connection, transaction);
        command.Parameters.AddWithValue(
            "userId", userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("bcode", (object?)bCode ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
}
