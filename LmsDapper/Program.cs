using Dapper;
using DocumentFormat.OpenXml.Office2010.ExcelAc;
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

record CourseRow(string Code, string Title, decimal CreditHours, string DepartmentName);
record LoginUser(long Id, string FirstName, byte Status);
record CourseSummary(string Code, string Title, decimal CreditHours, int DepartmentId);
record Dashboard(int ActiveStudents, int OpenSections, int UnpaidInvoices);

enum InvoiceStatus : byte
{
    Draft = 1,
    Issued = 2,
    PartiallyPaid = 3,
    Paid = 4,
    Void = 5,
    Overdue = 6
}