using System.Diagnostics.Contracts;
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


record ReadyCourse(string CourseCode, string CourseTitle, decimal CreditHours, int PublishedModules);
