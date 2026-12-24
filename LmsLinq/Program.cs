using LmsLinq;
using LmsLinq.Data;
using LmsLinq.Models;

var db = LmsDb.CreateSeeded(seed: 42);

// Q01
Console.WriteLine("=== Q01 ===");

var q01AiDepartment = db.DepartmentList.SingleOrDefault(department => department.Code == "AI");
var q01AiCourses = q01AiDepartment?.Courses
    .Where(course => course.IsActive
                     && course.CreditHours >= 3m
    )
    .Select(course => new ReadyCourse(
        CourseCode: course.Code,
        CourseTitle: course.Title,
        CreditHours: course.CreditHours,
        PublishedModules: course.Modules.Count(module => module.IsPublished)
    ))
    .Where(course => course.PublishedModules >= 1)
    .OrderByDescending(course => course.CreditHours)
    .ThenBy(course => course.CourseTitle);

if (q01AiCourses is not null)
{
    foreach (var course in q01AiCourses)
    {
        Console.WriteLine($"{course.CourseCode} | {course.CourseTitle} | {course.CreditHours} | {course.PublishedModules}");
    }
}

// Q02
Console.WriteLine("=== Q02 ===");

var q02 = db.SectionList
    .Where(section => section.Term.TermCode == "2026-SPRING"
                      && section.Course.Department.Code == "CS"
    )
    .SelectMany(section => section.Instructors, (section, sectionInstructor) => new
    {
        SectionId = section.Id,
        CourseId = section.CourseId,
        Instructor = sectionInstructor.Instructor
    })
    .GroupBy(row => new
    {
        row.Instructor.Id,
        row.Instructor.User.FirstName,
        row.Instructor.User.LastName,
        row.Instructor.AcademicTitle
    })
    .Select(group =>
        new CsInstructor(
            FullName: $"{group.Key.FirstName} {group.Key.LastName}",
            AcademicTitle: group.Key.AcademicTitle ?? "TBD",
            Sections: group.Count(),
            DifferentCourses: group.Select(row => row.CourseId).Distinct().Count()
        )
    )
    .OrderByDescending(instructor => instructor.Sections)
    .ThenBy(instructor => instructor.FullName);
foreach (var instructor in q02)
{
    Console.WriteLine(
        $"{instructor.FullName} | {instructor.AcademicTitle} | {instructor.Sections} | {instructor.DifferentCourses}");
}

// Q03
Console.WriteLine("=== Q03 ===");

var q03 = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore.HasValue)
    .GroupBy(enrollment => new
    {
        DepartmentCode = enrollment.Section.Course.Department.Code,
        TermCode = enrollment.Section.Term.TermCode,
        StartDate = enrollment.Section.Term.StartDate
    }, (enrollment) => enrollment.FinalScore)
    .Select(group => new
    {
        group.Key.TermCode,
        group.Key.DepartmentCode,
        group.Key.StartDate,
        Graded = group.Count(),
        AverageScore = group.Average()
    })
    .Where(row => row.Graded >= 50)
    .OrderBy(row => row.StartDate)
    .ThenByDescending(row => row.AverageScore);

foreach (var row in q03)
{
    Console.WriteLine($"{row.TermCode} | {row.DepartmentCode} | {row.Graded} | {row.AverageScore:F2}");
}


record ReadyCourse(string CourseCode, string CourseTitle, decimal CreditHours, int PublishedModules);
record CsInstructor(string FullName, string AcademicTitle, int Sections, int DifferentCourses);