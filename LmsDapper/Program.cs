using Dapper;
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

record CourseRow(string Code, string Title, decimal CreditHours, string DepartmentName);