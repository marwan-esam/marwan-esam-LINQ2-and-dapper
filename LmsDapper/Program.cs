using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices.ComTypes;
using ClosedXML.Excel;
using Dapper;
using DocumentFormat.OpenXml.Office2010.ExcelAc;
using DocumentFormat.OpenXml.Office2016.Drawing.Command;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddUserSecrets<Program>(optional: true)
    .Build();
    
var connectionString = config.GetConnectionString("LmsTrainingLab")
    ?? throw new InvalidOperationException("Missing connection string");

// D01
Console.WriteLine("=== D01 ===");

async Task<IEnumerable<CourseRow>> SearchCoursesAsync(string? departmentCode, string? titleWord, decimal? minimumCreditHours, int page,
    int pageSize = 10)
{
    await using var connection = new SqlConnection(connectionString);
    var parameters = new DynamicParameters();


    var sql = """
              SELECT c.Code, c.Title, c.CreditHours, d.Name AS DepartmentName
              FROM academic.Courses c
              INNER JOIN academic.Departments d 
                ON c.DepartmentId = d.Id
              WHERE 1 = 1
              """;
    if (!string.IsNullOrWhiteSpace(departmentCode))
    {
        sql += " AND d.Code = @DepartmentCode";
        parameters.Add("DepartmentCode", departmentCode);
    }
    if (!string.IsNullOrWhiteSpace(titleWord))
    {
        sql += " AND c.Title LIKE @CourseTitle";
        parameters.Add("CourseTitle", $"%{titleWord}%");
    }
    if (minimumCreditHours.HasValue)
    {
        sql += " AND c.CreditHours >= @CourseMinimumCreditHours";
        parameters.Add("CourseMinimumCreditHours", minimumCreditHours);
    }

    sql += """
            
            ORDER BY c.Title ASC
            OFFSET (@PageNumber - 1) * @PageSize ROWS
            FETCH NEXT @PageSize ROWS ONLY;
           """;
    parameters.Add("PageNumber", page);
    parameters.Add("PageSize", pageSize);

    var courses = await connection.QueryAsync<CourseRow>(sql, parameters);

    return courses;
}

Console.WriteLine("== page 1 ==");
var page1CoursesWithConditions = await SearchCoursesAsync("CS", "data", 3, 1);
foreach (var course in page1CoursesWithConditions)
{
    Console.WriteLine($"1 | {course.Code} | {course.Title} | {course.CreditHours} | {course.DepartmentName}");
}

Console.WriteLine("== page 2 ==");
var page2CoursesWithoutConditions = await SearchCoursesAsync(null, null, null, 2);
foreach (var course in page2CoursesWithoutConditions)
{
    Console.WriteLine($"2 | {course.Code} | {course.Title} | {course.CreditHours} | {course.DepartmentName}");
}

// D02
Console.WriteLine("=== D02 ===");

async Task<LoginUser?> FindUserByEmailAsync(string email)
{
    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT u.Id, u.FirstName, u.Status
              FROM [identity].Users u
              WHERE u.Email = @Email
              """;
    var user = await connection.QuerySingleOrDefaultAsync<LoginUser>(sql, new {Email = email});
    // SingleOrDefault ensures there is only one user with that email in case of a missing unique constraint or a bug
    // FirstOrDefault only finds the first occurrence without checking for duplicates.
    return user;
}

var existentUser = await FindUserByEmailAsync("farah.adams.003@faculty.northbridge.edu");
var nonExistentUser = await FindUserByEmailAsync("ghost@simulation.academy");

Console.WriteLine(existentUser is not null? $"welcome {existentUser.FirstName}" : "wrong e-mail or password");
Console.WriteLine(nonExistentUser is not null? $"welcome {nonExistentUser.FirstName}" : "wrong e-mail or password");

// D03
Console.WriteLine("=== D03 ===");

async Task AddCourseAsync(string code, string departmentCode, string initialTitle, decimal initialCreditHours, string newTitle, decimal newCreditHours)
{
    await using var connection = new SqlConnection(connectionString);
    var searchCourseSql = """
                          SELECT c.Id
                          FROM academic.Courses c
                          WHERE c.Code = @Code;
                          """;
    var courseId = await connection.QueryFirstOrDefaultAsync<int?>(searchCourseSql, new { Code = code });
    if (courseId is not null)
    {
        Console.WriteLine($"{code} already exists (Id {courseId})");
    } 
    else
    {
        var searchDepartmentIdSql = """
                                    SELECT d.Id
                                    FROM academic.Departments d
                                    WHERE d.Code = @Code;
                                    """;
        var departmentId = await connection.QuerySingleOrDefaultAsync<int?>(searchDepartmentIdSql, new { Code = departmentCode });
        if (!departmentId.HasValue)
        {
            Console.WriteLine("ERROR: Incorrect department code");
            return;
        }

        var createNewCourseSql = """
                                 INSERT INTO academic.Courses (Code, Title, CreditHours, DepartmentId)
                                 OUTPUT INSERTED.Id
                                    VALUES (@Code, @Title, @CreditHours, @DepartmentId);
                                 """;
        
        var newCourseId = await connection.ExecuteScalarAsync<int?>(createNewCourseSql, new
        {
            Code = code,
            Title = initialTitle,
            CreditHours = initialCreditHours,
            DepartmentId = departmentId!.Value
        });

        if (newCourseId.HasValue)
        {
            Console.WriteLine($"created {code}, Id {newCourseId}");
        }
        else
        {
            Console.WriteLine("ERROR: Failed Course Insertion");
            return;
        }
    }
    
    var updateCourseSql = """
                          UPDATE academic.Courses
                            SET Title = @Title,
                                CreditHours = @CreditHours
                            WHERE Code = @Code
                                AND (Title <> @Title OR CreditHours <> @CreditHours); 
                          """;
    var updatedRows = await connection.ExecuteAsync(updateCourseSql, new
    {
        Title = newTitle,
        CreditHours = newCreditHours,
        Code = code
    });
    Console.WriteLine($"{updatedRows} rows updated" + (updatedRows == 0 ? ": already up to date" : ""));

    var verifyCourseSql = """
                          SELECT c.Code, c.Title, c.CreditHours, c.DepartmentId
                          FROM academic.Courses c
                          WHERE c.Code = @Code;
                          """;
    var updatedCourse =
        await connection.QuerySingleAsync<CourseSummary?>(verifyCourseSql, new { Code = code });
    if (updatedCourse is null)
    {
        Console.WriteLine("Error: Failed course retrieval");
        return;
    }

    Console.WriteLine($"{updatedCourse.Code} | {updatedCourse.Title} | {updatedCourse.CreditHours:N0} h");
}

Console.WriteLine("== First Run ==");
await AddCourseAsync("CS999", "CS", "Cloud Security", 3, "Cloud Security Engineering", 4);


Console.WriteLine("== Second Run ==");
await AddCourseAsync("CS999", "CS", "Cloud Security", 3, "Cloud Security Engineering", 4);


// D04
Console.WriteLine("=== D04 ===");

async Task<Dashboard> GetDashboardAsync()
{
    await using var connection = new SqlConnection(connectionString);

    var sql = """
              SELECT 
              (
                SELECT 
                    COUNT(*) 
                FROM [identity].StudentProfiles sp
                INNER JOIN [identity].Users u
                    ON sp.UserId = u.Id
                WHERE u.Status = @ActiveUserStatus AND u.IsDeleted = @IsDeleted
              ) AS ActiveStudents,
              (
                  SELECT 
                      COUNT(*)
                  FROM delivery.Sections s
                  WHERE s.Status = @OpenSectionStatus AND s.TermId = (
                      SELECT TOP 1
                        t.Id
                      FROM delivery.AcademicTerms t
                      WHERE t.Status = @TermStatus
                      ORDER BY t.StartDate DESC
                  ) 
              ) AS OpenSections,
              (
                  SELECT COUNT(*)
                  FROM finance.Invoices
                  WHERE TotalAmount > PaidAmount AND Status IN @UnpaidStatuses
              ) AS UnpaidInvoices;
              """;
    var dashboard = await connection.QuerySingleAsync<Dashboard>(sql, new
    {
        ActiveUserStatus = 1,
        OpenSectionStatus = 1,
        IsDeleted = false,
        TermStatus = 1,
        UnpaidStatuses = new List<byte>()
            { (byte)InvoiceStatus.Issued, (byte)InvoiceStatus.PartiallyPaid, (byte)InvoiceStatus.Overdue }
    });
    return dashboard;
}

var dashboard = await GetDashboardAsync();
Console.WriteLine($"{dashboard.ActiveStudents} | {dashboard.OpenSections} | {dashboard.UnpaidInvoices}");

// D05
Console.WriteLine("=== D05 ===");

async Task<int?> GetCurrentTermIdAsync()
{
    await using var connection = new SqlConnection(connectionString);
    var currentTermStatus = 1;
    var sql = """
              SELECT TOP 1 Id
              FROM delivery.AcademicTerms
              WHERE Status = @CurrentTermStatus
              ORDER BY StartDate DESC
              """;
    var currentTermId = await connection.QueryFirstOrDefaultAsync<int?>(sql, new { CurrentTermStatus = currentTermStatus });
    return currentTermId;
}

async Task<long?> GetSectionListAsync(int? currentTermId)
{
    if (!currentTermId.HasValue) return null;
    var stopwatch = Stopwatch.StartNew();
    await using var connection = new SqlConnection(connectionString);
    var sections = await connection.QueryAsync<Section>(
        "SELECT * FROM delivery.Sections WHERE TermId = @TermId",
        new { TermId = currentTermId });
    foreach (var section in sections)
    {
        var course = await connection.QueryFirstAsync<Course>(
            "SELECT * FROM academic.Courses WHERE Id = @Id",
            new { Id = section.CourseId });
        var students = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM delivery.Enrollments WHERE SectionId = @Id",
            new { Id = section.Id });
        Console.WriteLine($"{section.SectionCode} | {course.Code} | {course.Title} | {students}");
    }
    // 2N + 1 query -> 1 for getting sections + 2 db trips per section which will grow linearly as the number of sections grows + we're getting everything (select *)
    stopwatch.Stop();
    return stopwatch.ElapsedMilliseconds;
}

async Task<long?> GetSectionListNewAsync(int? currentTermId)
{
    if (!currentTermId.HasValue) return null;
    var stopwatch = Stopwatch.StartNew();
    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT 
                  s.SectionCode,
                  c.Code AS CourseCode,
                  c.Title AS CourseTitle,
                  COUNT(e.Id) AS Students
              FROM delivery.Sections s 
              INNER JOIN academic.Courses c
                ON s.CourseId = c.Id
              LEFT JOIN delivery.Enrollments e
                ON e.SectionId = s.Id
              WHERE s.TermId = @TermId
              GROUP BY s.Id, s.SectionCode, c.Code, c.Title
              """;
    var sectionRows = await connection.QueryAsync<SectionRow>(sql, new {TermId = currentTermId});

    foreach (var row in sectionRows)
    {
        Console.WriteLine($"{row.SectionCode} | {row.CourseCode} | {row.CourseTitle} | {row.Students}");
    }

    stopwatch.Stop();
    return stopwatch.ElapsedMilliseconds;
}

var currentTermId = await GetCurrentTermIdAsync();
var elapsedOld = await GetSectionListAsync(currentTermId);
var elapsedNew = await GetSectionListNewAsync(currentTermId);
Console.WriteLine($"old elapsed milliseconds took {elapsedOld}");
Console.WriteLine($"new elapsed milliseconds took {elapsedNew}");

// D06
Console.WriteLine("=== D06 ===");

async Task<IEnumerable<Section>> GetCurrentTermSections(int? currentTermId)
{
    if (!currentTermId.HasValue) return [];

    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT
                  s.Id,
                  s.CourseId,
                  s.TermId,
                  s.SectionCode,
                  s.Capacity,
                  c.Id,
                  c.DepartmentId,
                  c.Code,
                  c.Title,
                  c.CreditHours
              FROM delivery.Sections s
              INNER JOIN academic.Courses c
                ON s.CourseId = c.Id
              WHERE s.TermId = @TermId
              ORDER BY s.SectionCode ASC
              """;

    var sections = await connection.QueryAsync<Section, Course, Section>(
        sql,
        (section, course) =>
        {
            section.Course = course;
            return section;
        }, // this works because by default splitting happens on the first Id column from the right (c.Id)
        new { TermId = currentTermId }
    );

    return sections;
}

var sections = await GetCurrentTermSections(currentTermId);

foreach (var section in sections)
{
    Console.WriteLine($"{section.SectionCode} | {section.Course?.Title}");
}

// D07
Console.WriteLine("=== D07 ===");

async Task<IEnumerable<Invoice>> GetTenBiggestUnpaidInvoices(int? currentTermId)
{
    if (!currentTermId.HasValue) return [];

    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT TOP 10
                i.InvoiceNumber,
                i.TotalAmount,
                i.PaidAmount,
                sp.StudentNumber,
                u.FirstName,
                u.LastName,
                u.Email
              FROM finance.Invoices i
              INNER JOIN [identity].StudentProfiles sp
                ON i.StudentId = sp.Id
              INNER JOIN [identity].Users u
                ON sp.UserId = u.Id
              WHERE i.TermId = @TermId AND i.TotalAmount > i.PaidAmount AND i.Status IN @UnpaidStatuses
              ORDER BY (i.TotalAmount - i.PaidAmount) DESC
              """;

    var invoices = await connection.QueryAsync<Invoice, StudentProfile, User, Invoice>(
        sql,
        (invoice, studentProfile, user) =>
        {
            invoice.Student = studentProfile;
            studentProfile.User = user;
            return invoice;
        },
        new
        {
            TermId = currentTermId, // note that current term currently has no students and thus no invoices. you can replace it with a term id of 1 if you want to see results
            UnpaidStatuses = new List<byte>() {(byte) InvoiceStatus.Issued, (byte) InvoiceStatus.PartiallyPaid, (byte) InvoiceStatus.Overdue}
        },
        splitOn: "StudentNumber,FirstName" 
        // if split on is omitted, it will default to splitting on 'Id' but won't find any, and so will throw an argument exception
    );

    return invoices;
}

var invoices = await GetTenBiggestUnpaidInvoices(currentTermId);

foreach (var invoice in invoices)
{
    var studentFullName = $"{invoice.Student?.User?.FirstName} {invoice.Student?.User?.LastName}";
    var remaining = invoice.TotalAmount - invoice.PaidAmount;
    Console.WriteLine($"{invoice.InvoiceNumber} | {invoice.Student?.StudentNumber} | {studentFullName} | {invoice.Student?.User?.Email} | {remaining:N2}");
}

// D08
Console.WriteLine("=== D08 ===");

async Task<Invoice?> GetOldestUnpaidInvoiceAsync()
{
    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT TOP 1
                Id,
                TotalAmount,
                PaidAmount
              FROM finance.Invoices
              WHERE TotalAmount > PaidAmount AND Status IN @UnpaidInvoices
              ORDER BY IssuedAtUtc ASC
              """;
    var invoice = await connection.QueryFirstOrDefaultAsync<Invoice?>(sql, new
    {
        UnpaidInvoices = new List<byte>()
        {
            (byte) InvoiceStatus.Issued,
            (byte) InvoiceStatus.PartiallyPaid,
            (byte) InvoiceStatus.Overdue
        }
    });

    return invoice;
}

async Task PayUnpaidInvoiceAsync(decimal amount, long? invoiceId)
{
    if (amount <= 0)
    {
        Console.WriteLine("rejected: amount must be more than 0");
        return;
    }
    if(!invoiceId.HasValue)
    {
        Console.WriteLine("rejected: no unpaid invoices were found");
        return;
    }

    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    await using var transaction = await connection.BeginTransactionAsync();
    var paymentInsertionSql = """
                              INSERT INTO finance.Payments (InvoiceId, PaymentMethodId, Amount, CreatedByUserId)
                              OUTPUT INSERTED.Id  
                                VALUES (@InvoiceId, @PaymentMethod, @Amount, @UserId)
                              """;
    var newPaymentId = await connection.ExecuteScalarAsync<long?>(
        paymentInsertionSql,
        new
        {
            InvoiceId = invoiceId,
            PaymentMethod = 1,
            Amount = amount,
            UserId = 327534
        },
        transaction: transaction
    );

    var addAmountSql = """
                       UPDATE finance.Invoices
                       SET PaidAmount = PaidAmount + @Amount
                       WHERE Id = @Id AND (TotalAmount - PaidAmount >= @Amount)
                       """;
    var updatedRows = await connection.ExecuteAsync(
        addAmountSql,
        new
        {
            Amount = amount,
            Id = invoiceId
        },
        transaction: transaction
    );

    if (updatedRows == 0)
    {
        await transaction.RollbackAsync();

        var invoicePaymentsCountSql = """
                                      SELECT COUNT(*)
                                      FROM finance.Payments
                                      WHERE invoiceId = @Id
                                      """;
        var payments = await connection.ExecuteScalarAsync<int?>(
            invoicePaymentsCountSql,
            new { Id = invoiceId }
        );

        Console.WriteLine($"rolled back: payment is more than the remaining amount (payments still {payments ?? 0})");
        return;
    }

    var checkRemainingAmountSql = """
                                  SELECT 
                                      InvoiceNumber,
                                      TotalAmount,
                                      PaidAmount
                                  FROM finance.Invoices
                                  WHERE Id = @Id
                                  """;
    var invoice = await connection.QueryFirstOrDefaultAsync<Invoice>(
        checkRemainingAmountSql, 
        new { Id = invoiceId },
            transaction: transaction
        );
    var remaining = invoice.TotalAmount - invoice.PaidAmount;

    if(remaining == 0)
    {
        var updateInvoiceStatusSql = """
                                     UPDATE finance.Invoices 
                                     SET Status = @PaidStatus
                                     WHERE Id = @Id
                                     """;
        await connection.ExecuteAsync(updateInvoiceStatusSql, new
        {
            PaidStatus = (byte)InvoiceStatus.Paid,
            Id = invoiceId
        }, transaction: transaction);

    }
    await transaction.CommitAsync();
    Console.WriteLine(remaining > 0
        ? $"payment {newPaymentId} recorded, remaining {remaining} EGP"
        : $"payment {newPaymentId} recorded, invoice {invoice.InvoiceNumber} is fully paid"
    );
}

var oldestUnpaidInvoice = await GetOldestUnpaidInvoiceAsync();

if (oldestUnpaidInvoice is not null)
{
    var remainingAfter500 = oldestUnpaidInvoice.TotalAmount - oldestUnpaidInvoice.PaidAmount - 500m;
    await PayUnpaidInvoiceAsync(500m, oldestUnpaidInvoice.Id);
    await PayUnpaidInvoiceAsync(remainingAfter500 + 100m, oldestUnpaidInvoice.Id);
    await PayUnpaidInvoiceAsync(0m, oldestUnpaidInvoice.Id);
    await PayUnpaidInvoiceAsync(remainingAfter500, oldestUnpaidInvoice.Id);
}

// D09
Console.WriteLine("=== D09 ===");

async Task<IEnumerable<TermStats>> GetTermStats(string courseCode)
{
    await using var connection = new SqlConnection(connectionString);
    var sql = """
              SELECT
                  t.TermCode,
                  SUM(CASE WHEN es.Code = @EnrolledCode THEN 1 ELSE 0 END) AS Enrolled,
                  SUM(CASE WHEN es.Code = @CompletedCode THEN 1 ELSE 0 END) AS Completed,
                  SUM(CASE WHEN es.Code = @FailedCode THEN 1 ELSE 0 END) AS Failed,
                  AVG(e.FinalScore) AS AverageScore
              FROM delivery.Enrollments e
              INNER JOIN ref.EnrollmentStatuses es
                ON e.EnrollmentStatusId = es.Id
              INNER JOIN delivery.Sections s
                ON e.SectionId = s.Id
              INNER JOIN academic.Courses c
                ON s.CourseId = c.Id
              INNER JOIN delivery.AcademicTerms t
                ON s.TermId = t.Id
              WHERE c.Code = @CourseCode
              GROUP BY t.TermCode, t.StartDate
              HAVING COUNT(e.Id) >= @MinEnrollments
              ORDER BY t.StartDate ASC
              """;

    var termsStats = await connection.QueryAsync<TermStats>(
        sql,
        new
        {
            EnrolledCode = "ENROLLED",
            CompletedCode = "COMPLETED",
            FailedCode = "FAILED",
            CourseCode = courseCode,
            MinEnrollments = 20
        }
    );

    return termsStats;
}

var termsStats = await GetTermStats("CS101");

foreach (var stat in termsStats)
{
    Console.WriteLine($"{stat.TermCode} | {stat.Enrolled} | {stat.Completed} | {stat.Failed} | {stat.AverageScore?.ToString("F2") ?? "N/A"}");
}

// D10
Console.WriteLine("=== D10 ===");

async Task<int> RetireCoursesAsync(string[] courses)
{
    await using var connection = new SqlConnection(connectionString);
    var sql = """
              UPDATE academic.Courses
              SET IsActive = @Inactive
              WHERE IsActive = @Active AND Code IN @Courses
              """;

    var coursesRetired = await connection.ExecuteAsync(sql, new
    {
        Courses = courses,
        Inactive = 0,
        Active = 1
    });

    return coursesRetired;
}

var firstCallRetiredCourses = await RetireCoursesAsync(["CS999", "OLD101", "OLD102"]);
var secondCallRetiredCourses = await RetireCoursesAsync(["CS999", "OLD101", "OLD102"]);

Console.WriteLine($"{firstCallRetiredCourses} courses retired");
Console.WriteLine($"{secondCallRetiredCourses} courses retired");

// B01
Console.WriteLine("=== B01 ===");

RepoDb.SqlServerGlobalConfiguration.UseSqlServer(RepoDb.GlobalConfiguration.Setup());
async Task BulkInsertStudents()
{
    await using var connection = new SqlConnection(connectionString);
    var existingStudents = await connection.QueryAsync<(string StudentNumber, decimal? CurrentGpa)>(
        "SELECT StudentNumber, CurrentGpa FROM [identity].StudentProfiles"
    );

    var existingGpaByNumber = existingStudents.ToDictionary(
        student => student.StudentNumber,
        student => student.CurrentGpa
    );

    var existingStudentNumbers = existingGpaByNumber.Keys.ToHashSet();

    using var workbook = new XLWorkbook(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "LmsLinq", "student-updates.xlsx")));
    var sheet = workbook.Worksheet("Students");
    var totalRows = 0;
    var unknownStudentsCount = 0;
    var invalidGpaCount = 0;
    var validByStudent = new Dictionary<string, StudentUpdate>();
    var duplicatesRemoved = 0;
    foreach (var row in sheet.RowsUsed().Skip(1))
    {
        var rowNumber = row.RowNumber();
        var studentNumber = row.Cell(1).GetString().Trim();
        var rawGpa = row.Cell(2).GetString().Trim();
        var rawPhone = row.Cell(3).GetString().Trim();
        decimal? gpa = null;
        string? phone = string.IsNullOrWhiteSpace(rawPhone) ? null : rawPhone;
        ++totalRows;

        if (!existingStudentNumbers.Contains(studentNumber))
        {
            Console.WriteLine($"{rowNumber}: {studentNumber} not found");
            unknownStudentsCount++;
            continue;
        }

        if (string.IsNullOrEmpty(rawGpa))
        {
            gpa = existingGpaByNumber[studentNumber];
        }
        else
        {
            var isValidGpa = decimal.TryParse(rawGpa, NumberStyles.Any, CultureInfo.InvariantCulture, out var result);
            if (isValidGpa && result is >= 0m and <= 4m)
            {
                gpa = result;
            }
            else
            {
                Console.WriteLine($"{rowNumber}: {rawGpa} has to be between 0 and 4");
                invalidGpaCount++;
                continue;
            }
        }

        if (validByStudent.ContainsKey(studentNumber))
        {
            duplicatesRemoved++;
        }

        validByStudent[studentNumber] = new StudentUpdate()
        {
            StudentNumber = studentNumber,
            CurrentGpa = gpa,
            EmergencyContactPhone = phone
        };
    }
    
    await connection.OpenAsync();
    await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

    var updated = await RepoDb.SqlConnectionExtension.BulkUpdateAsync(
        connection,
        tableName: "[identity].StudentProfiles",
        entities: validByStudent.Values,
        qualifiers: student => student.StudentNumber,
        transaction: transaction
    );

    await transaction.CommitAsync();

    Console.WriteLine($"Rows in file: {totalRows:N0}");
    Console.WriteLine($"Rejected: {unknownStudentsCount + invalidGpaCount:N0} ({unknownStudentsCount} unknown student number, {invalidGpaCount} invalid GPA)");
    Console.WriteLine($"Duplicates removed: {duplicatesRemoved:N0}");
    Console.WriteLine($"Sent to database: {validByStudent.Count:N0}");
    Console.WriteLine($"Updated in database: {updated:N0}");
}

await BulkInsertStudents();

record CourseRow(string Code, string Title, decimal CreditHours, string DepartmentName);
record LoginUser(long Id, string FirstName, byte Status);
record CourseSummary(string Code, string Title, decimal CreditHours, int DepartmentId);
record Dashboard(int ActiveStudents, int OpenSections, int UnpaidInvoices);
record SectionRow(string SectionCode, string CourseCode, string CourseTitle, int Students);
record TermStats(string TermCode, int Enrolled, int Completed, int Failed, decimal? AverageScore);

enum InvoiceStatus : byte
{
    Draft = 1,
    Issued = 2,
    PartiallyPaid = 3,
    Paid = 4,
    Void = 5,
    Overdue = 6
}

public class Section
{
    public long Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int TermId { get; set; }
    public string SectionCode { get; set; } = "";
    public short Capacity { get; set; }
    public string? Location { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public byte DeliveryMode { get; set; }
    public byte Status { get; set; }
}

public class Course
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public decimal CreditHours { get; set; }
    public decimal PassingScore { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public decimal Price { get; set; }
}

public class Invoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public StudentProfile? Student { get; set; }
}

public class StudentProfile
{
    public string StudentNumber { get; set; } = "";
    public User? User { get; set; }
}

public class User
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
}

public class StudentUpdate
{
    public string StudentNumber { get; set; } = "";
    public decimal? CurrentGpa { get; set; }
    public string? EmergencyContactPhone { get; set; }
}