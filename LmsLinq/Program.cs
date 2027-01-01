using System.ComponentModel;
using System.Globalization;
using System.Runtime.Intrinsics.X86;
using System.Threading.Tasks.Dataflow;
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

// Q04
Console.WriteLine("=== Q04 ===");

var q04 = db.InvoiceList
    .AggregateBy(
        keySelector: invoice =>
        {
            var fullName = $"{invoice.Student.User.FirstName} {invoice.Student.User.LastName}";
            return (StudentNumber: invoice.Student.StudentNumber, StudentName: fullName);
        },
        seed: (Owed: 0m, Invoices: 0),
        func: (tuple, invoice) =>
            (Owed: tuple.Owed + invoice.TotalAmount - invoice.PaidAmount, Invoices: tuple.Invoices + 1)
    )
    .Select(pair => new
    {
        StudentNumber = pair.Key.StudentNumber,
        StudentName = pair.Key.StudentName,
        Owed = pair.Value.Owed,
        Invoices = pair.Value.Invoices
    })
    .Where(student => student.Owed > 15000m)
    .OrderByDescending(student => student.Owed)
    .ThenBy(student => student.StudentNumber);

foreach (var student in q04)
{
    Console.WriteLine($"{student.StudentNumber} | {student.StudentName} | {student.Invoices} | {student.Owed:N0}");
}

// Q05
Console.WriteLine("=== Q05 ===");

var q05 = db.AcademicTermList
    .LeftJoin(db.InvoiceList,
        term => term.Id,
        invoice => invoice.TermId,
        (term, invoice) => new
        {
            term.StartDate,
            term.TermCode,
            invoice?.TotalAmount,
            invoice?.PaidAmount,
        }
    )
    .GroupBy(row => new { row.TermCode, row.StartDate })
    .OrderBy(group => group.Key.StartDate)
    .Select(group => new
    {
        TermCode = group.Key.TermCode,
        Invoices = group.Count(row => row.TotalAmount.HasValue),
        Billed = group.Sum(row => row.TotalAmount ?? 0m),
        Collected = group.Sum(row => row.PaidAmount ?? 0m)
    });

foreach (var term in q05)
{
    Console.WriteLine($"{term.TermCode} | {term.Invoices} | {term.Billed:N0} | {term.Collected:N0}");
}

// Q06
Console.WriteLine("=== Q06 ===");

var q06 = db.EnrollmentList
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "FAILED")
    .Join(db.EnrollmentList.Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED"),
        enrollment => new { enrollment.Student.StudentNumber, enrollment.Section.Course.Code },
        enrollment => new { enrollment.Student.StudentNumber, enrollment.Section.Course.Code },
        (failed, passed) => new
        {
            failed.Student.StudentNumber,
            CourseCode = failed.Section.Course.Code,
            FirstEnrollmentTermStartDate = failed.Section.Term.StartDate,
            FirstEnrollmentTermCode = failed.Section.Term.TermCode,
            passed.FinalScore,
            SecondEnrollmentTermCode = passed.Section.Term.TermCode,
            SecondEnrollmentTermStartDate = passed.Section.Term.StartDate
        }
    )
    .Where(row => row.FirstEnrollmentTermStartDate < row.SecondEnrollmentTermStartDate 
                  && row.FinalScore.HasValue
    )
    .OrderBy(row => row.FirstEnrollmentTermStartDate)
    .DistinctBy(row => new{row.StudentNumber, row.CourseCode})
    .OrderBy(row => row.StudentNumber)
    .ThenBy(row => row.CourseCode)
    .Select(row => new
    {
        StudentNumber = row.StudentNumber,
        CourseCode = row.CourseCode,
        FailedIn = row.FirstEnrollmentTermCode,
        PassedIn = row.SecondEnrollmentTermCode,
        PassingScore = row.FinalScore ?? 0m
    });

foreach (var student in q06)
{
    Console.WriteLine($"{student.StudentNumber} | {student.CourseCode} | {student.FailedIn} | {student.PassedIn} | {student.PassingScore:F2}");
}

// Q07
Console.WriteLine("=== Q07 ===");

var q07Student = db.StudentList
    .FirstOrDefault(student => student.StudentNumber == "S202000001");

var q07StudentActiveMembership = q07Student?.Memberships
    .SingleOrDefault(membership => membership.IsActive);

var q07CompletedCoursesIds = q07StudentActiveMembership?.Enrollments
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED")
    .Select(enrollment => enrollment.Section.CourseId);

var q07RequiredCourses = db.ProgramCourseList
    .Where(programCourse => programCourse.ProgramId == q07StudentActiveMembership?.ProgramId && programCourse.IsRequired)
    .ExceptBy(
        q07CompletedCoursesIds ?? [],
        programCourse => programCourse.CourseId
    )
    .Select(course => new
    {
        course.RecommendedTerm,
        CourseCode = course.Course.Code,
        CourseTitle = course.Course.Title
    })
    .OrderBy(course => course.RecommendedTerm)
    .ThenBy(course => course.CourseCode);

foreach (var course in q07RequiredCourses)
{
    Console.WriteLine($"{course.RecommendedTerm} | {course.CourseCode} | {course.CourseTitle}");
}


// Q08
Console.WriteLine("=== Q08 ===");

var q08BusiestSection = db.SectionList
    .Where(section => section.Term.TermCode == "2026-SPRING")
    .MaxBy(section => section.Enrollments.Count);

var q08 = q08BusiestSection?.Instructors
    .Select(instructor => (Section: instructor.Section.SectionCode, Role: "Instructor",
        Email: instructor.Instructor.User.Email))
    .UnionBy(
        q08BusiestSection?.Enrollments
            .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
            .Select(enrollment => (Section: enrollment.Section.SectionCode, Role: "Student",
                Email: enrollment.Student.User.Email))
        ?? []
        ,
        recipient => recipient.Email,
        StringComparer.OrdinalIgnoreCase
    )
    .OrderBy(row => row.Role)
    .ThenBy(row => row.Email, StringComparer.OrdinalIgnoreCase);

if (q08 != null)
    foreach (var person in q08)
    {
        Console.WriteLine($"{person.Section} | {person.Role} | {person.Email}");
    }

// Q09
Console.WriteLine("=== Q09 ===");

var q09ScoresByStudentCourse = db.EnrollmentList
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED" && enrollment.FinalScore.HasValue)
    .ToLookup(
        enrollment => (enrollment.Student.StudentNumber, enrollment.Section.Course.Code),
        enrollment => enrollment.FinalScore!.Value
    );

var q09 = db.EnrollmentList
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED"
                         && enrollment.Section.Course.Department.Code == "CS"
                         && enrollment.Section.Term.TermCode == "2026-SPRING"
    )
    .SelectMany(enrollment => enrollment.Section.Course.Prerequisites,
        (enrollment, prerequisite) => (enrollment, prerequisite)
    )
    .Where(pair =>
        !q09ScoresByStudentCourse[(pair.enrollment.Student.StudentNumber, pair.prerequisite.PrerequisiteCourse.Code)]
            .Any(finalScore => finalScore >= pair.prerequisite.MinimumGradePercent))
    .Select(pair => new
    {
        StudentNumber = pair.enrollment.Student.StudentNumber,
        EnrolledCourse = pair.enrollment.Section.Course.Code,
        MissingCourse = pair.prerequisite.PrerequisiteCourse.Code,
        MinimumGrade = pair.prerequisite.MinimumGradePercent
    })
    .OrderBy(student => student.EnrolledCourse)
    .ThenBy(student => student.StudentNumber);

foreach (var student in q09)
{
    Console.WriteLine($"{student.StudentNumber} | {student.EnrolledCourse} | {student.MissingCourse} | {student.MinimumGrade}");
}

// Q10
Console.WriteLine("=== Q10 ===");

var q10CurrentTerm = db.AcademicTermList
    .Where(term => term.Status == 1)
    .OrderByDescending(term => term.StartDate)
    .FirstOrDefault();

var q10CurrentTermSections = db.SectionList
    .Where(section => section.TermId == q10CurrentTerm?.Id)
    .ToDictionary(section => section.Id);

var q10 = db.EnrollmentList
    .Where(enrollment => q10CurrentTermSections.ContainsKey(enrollment.SectionId)
                         && enrollment.EnrollmentStatus.CountsTowardCapacity
    )
    .CountBy(enrollment => enrollment.SectionId)
    .Select(group => new
    {
        Section = q10CurrentTermSections[group.Key].SectionCode,
        CourseCode = q10CurrentTermSections[group.Key].Course.Code,
        Capacity = q10CurrentTermSections[group.Key].Capacity,
        Enrolled = group.Value
    })
    .Where(section => section.Enrolled > section.Capacity)
    .Select(section => new
    {
        section.Section,
        section.CourseCode,
        section.Capacity,
        section.Enrolled,
        OverBy = section.Enrolled - section.Capacity
    })
    .OrderByDescending(section => section.OverBy)
    .ThenBy(section => section.Section);

foreach (var section in q10)
{
    Console.WriteLine($"{section.Section} | {section.CourseCode} | {section.Capacity} | {section.Enrolled} | {section.OverBy}");
}

// Q11
Console.WriteLine("=== Q11 ===");

var q11CountByGrade = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == "2025-SPRING"
                         && enrollment.Section.Course.Department.Code == "CS"
                         && enrollment.FinalGrade is not null
    )
    .CountBy(enrollment => enrollment.FinalGrade)
    .ToList();

var q11Total = q11CountByGrade.Sum(pair => pair.Value);

var q11 = q11CountByGrade
    .Select(gradeDistro => new
    {
        Grade = gradeDistro.Key,
        Students = gradeDistro.Value,
        Percent = 100.0m * gradeDistro.Value / q11Total
    })
    .OrderBy(gradeDistro => gradeDistro.Grade);

foreach (var grade in q11)
{
    Console.WriteLine($"{grade.Grade} | {grade.Students} | {grade.Percent:F1}%");
}

// Q12
Console.WriteLine("=== Q12 ===");

var q12 = db.ProgramList
    .Where(program => program.IsActive && !program.IsDeleted)
    .Select(program => new
    {
        ProgramCode = program.Code,
        StudyPath = program.ProgramCourses
            .Where(programCourse => programCourse.IsRequired)
            .OrderBy(programCourse => programCourse.RecommendedTerm)
            .ThenBy(programCourse => programCourse.Course.Code)
            .Take(5)
            .Select(programCourse => programCourse.Course.Code)
            .Aggregate(seed: "", (path, code) => path.Length == 0 ? code : $"{path} -> {code}")
    })
    .OrderBy(program => program.ProgramCode);

foreach (var program in q12)
{
    Console.WriteLine($"{program.ProgramCode} | {program.StudyPath}");
}

// Q13
Console.WriteLine("=== Q13 ===");

var q13CoursesWithMoreThanOneSection = db.CourseList
    .Where(course => course.Department.Code == "CS")
    .Select(course => new
    {
        CourseCode = course.Code,
        Sections = course.Sections.Where(section => section.Term.TermCode == "2026-SPRING").ToList()
    })
    .Where(course => course.Sections.Count > 1)
    .Select(course => new
    {
        course.CourseCode,
        BusiestSection = course.Sections.MaxBy(section => section.Enrollments.Count)!,
        QuitestSection = course.Sections.MinBy(section => section.Enrollments.Count)!
    })
    .Select(course => new
    {
        CourseCode = course.CourseCode,
        BusiestSection = course.BusiestSection.SectionCode,
        BusiestSectionStudents = course.BusiestSection.Enrollments.Count,
        QuitestSection = course.QuitestSection.SectionCode,
        QuitestSectionStudents = course.QuitestSection.Enrollments.Count
    })
    .OrderBy(course => course.CourseCode);

foreach (var course in q13CoursesWithMoreThanOneSection)
{
    Console.WriteLine($"{course.CourseCode} | {course.BusiestSection} | {course.BusiestSectionStudents} | {course.QuitestSection} | {course.QuitestSectionStudents}");
}

// Q14
Console.WriteLine("=== Q14 ===");

var q14 = db.SectionList
    .Where(section => section.Course.Code == "CS101" && section.Term.TermCode == "2026-SPRING")
    .SelectMany(section => section.Enrollments.Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED"))
    .OrderBy(enrollment => enrollment.Student.User.LastName)
    .ThenBy(enrollment => enrollment.Student.User.FirstName)
    .ThenBy(enrollment => enrollment.Student.StudentNumber)
    .Select(enrollment => enrollment.Student.StudentNumber)
    .Chunk(40)
    .Select((hall, index) => new
    {
        Hall = $"Hall {index + 1}",
        SeatsUsed = hall.Length,
        FirstStudent = hall[0],
        LastStudent = hall[^1]
    });

foreach (var hall in q14)
{
    Console.WriteLine($"{hall.Hall} | {hall.SeatsUsed} | {hall.FirstStudent} | {hall.LastStudent}");
}

// Q15
Console.WriteLine("=== Q15 ===");

var pageSize = 10;
var pageNumber = 3;

var q15OrderedStudents = db.StudentList
    .Where(student => student.CurrentGpa.HasValue)
    .OrderByDescending(student => student.CurrentGpa)
    .ThenBy(student => student.StudentNumber)
    .Index()
    .Select((entry) => new
    {
        Rank = entry.Index + 1,
        StudentNumber = entry.Item.StudentNumber,
        StudentName = $"{entry.Item.User.FirstName} {entry.Item.User.LastName}",
        Gpa = entry.Item.CurrentGpa
    }).ToList();


var q15Page3StudentsPlus100th = q15OrderedStudents
    .Skip((pageNumber - 1) * pageSize)
    .Take(pageSize)
    .Append(q15OrderedStudents.ElementAtOrDefault(99));

foreach (var student in q15Page3StudentsPlus100th)
{
    if (student is null) continue;
    Console.WriteLine($"{student.Rank} | {student.StudentNumber} | {student.StudentName} | {student.Gpa:F2}");
}

// Q16
Console.WriteLine("=== Q16 ===");

var q16MostGradedCourse = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore.HasValue)
    .CountBy(enrollment => enrollment.Section.Course.Code)
    .MaxBy(pair => pair.Value);

var q16LastFourTerms = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Course.Code == q16MostGradedCourse.Key
        && enrollment.FinalScore.HasValue)
    .GroupBy(enrollment => new{enrollment.Section.Term.StartDate, enrollment.Section.Term.TermCode})
    .Select(group => new
    {
        StartDate = group.Key.StartDate,
        Term = group.Key.TermCode,
        AverageScore = group.Average(enrollment => enrollment.FinalScore)
    })
    .OrderBy(row => row.StartDate)
    .TakeLast(4)
    .ToList();

var q16 = q16LastFourTerms.Zip(q16LastFourTerms.Skip(1), (prev, curr) => new
{
    CourseCode = q16MostGradedCourse.Key,
    Term = curr.Term,
    AverageScore = curr.AverageScore,
    Change = curr.AverageScore - prev.AverageScore
});

foreach (var course in q16)
{
    Console.WriteLine($"{course.CourseCode} | {course.Term} | {course.AverageScore:F2} | {course.Change:+0.00;-0.00;0.00}");
}

// Q17
Console.WriteLine("=== Q17 ===");

var q17WalletStudentIds = db.StudentList
    .Where(student =>
        student.Invoices.Any(invoice => invoice.Payments.Any(payment => payment.PaymentMethod.Code == "WALLET")))
    .Select(student => student.Id)
    .ToHashSet();

var q17 = db.InvoiceList
    .Where(invoice =>  invoice.PaidAmount < invoice.TotalAmount
                      && q17WalletStudentIds.Contains(invoice.Student.Id)
    )
    .GroupBy(invoice => invoice.Student.StudentNumber)
    .Select(group => new
    {
        StudentNumber = group.Key,
        StudentName = $"{group.First().Student.User.FirstName} {group.First().Student.User.LastName}",
        OpenInvoices = group.Count(),
        Remaining = group.Sum(invoice => invoice.TotalAmount - invoice.PaidAmount)
    })
    .OrderByDescending(student => student.Remaining)
    .ThenBy(student => student.StudentNumber);

foreach (var student in q17)
{
    Console.WriteLine($"{student.StudentNumber} | {student.StudentName} | {student.OpenInvoices} | {student.Remaining:N0}");
}

// Q18
Console.WriteLine("=== Q18 ===");

var q18 = db.EnrollmentList
    .OrderByDescending(enrollment => enrollment.EnrolledAtUtc)
    .ThenByDescending(enrollment => enrollment.Id)
    .DistinctBy(enrollment => enrollment.StudentId)
    .Where(enrollment => enrollment.EnrollmentStatus.Code is "DROPPED" or "WITHDRAWN")
    .Select(enrollment => new
    {
        StudentNumber = enrollment.Student.StudentNumber,
        CourseCode = enrollment.Section.Course.Code,
        Status = enrollment.EnrollmentStatus.Name,
        EnrolledOn = enrollment.EnrolledAtUtc
    })
    .OrderBy(student => student.StudentNumber);

foreach (var student in q18)
{
    Console.WriteLine($"{student.StudentNumber} | {student.CourseCode} | {student.Status} | {student.EnrolledOn:yyyy-MM-dd}");
}

// Q19
Console.WriteLine("=== Q19 ===");

var q19 = db.AttemptAnswerList
    .Where(answer => answer.SelectedChoice is not null)
    .GroupBy(answer => new{answer.QuestionId, answer.Question.Prompt})
    .Select(group => new
    {
        QuestionId = group.Key.QuestionId,
        Prompt = group.Key.Prompt.Length >= 30 ? group.Key.Prompt[..30] : group.Key.Prompt,
        Answers = group.Count(),
        Correct = group.Average(answer => answer.SelectedChoice!.IsCorrect ? 1m : 0m) * 100
    })
    .Where(question => question.Answers >= 50)
    .OrderBy(question => question.Correct)
    .ThenBy(question => question.QuestionId)
    .Take(10);

foreach (var question in q19)
{
    Console.WriteLine($"{question.QuestionId} | {question.Prompt} | {question.Answers} | {question.Correct:F1}%");
}
    
// Q20
Console.WriteLine("=== Q20 ===");

var q20 = db.ProgramMembershipList
    .Where(membership => membership.IsActive && !membership.Program.IsDeleted)
    .Select(membership => new
        {
            membership.Student,
            ProgramCode = membership.Program.Code,
            Courses = membership.Program.ProgramCourses
                .Where(course => course.IsRequired
                                 && course.RecommendedTerm == 1
                ).ToList()
        }
    )
    .Where(row => row.Courses.Count > 0
                   && row.Courses
                       .All(course => row.Student.Enrollments
                           .Any(enrollment =>  enrollment.Section.CourseId == course.CourseId
                                              && enrollment.FinalScore.HasValue
                                              && enrollment.FinalScore >= course.Course.PassingScore
                                              && enrollment.EnrollmentStatus.Code == "COMPLETED"
                           )
                       )
    )
    .Select(row => new
    {
        ProgramCode = row.ProgramCode,
        StudentNumber = row.Student.StudentNumber,
        StudentName = $"{row.Student.User.FirstName} {row.Student.User.LastName}",
        FirstTermCourses = row.Courses.Count
    })
    .OrderBy(student => student.ProgramCode)
    .ThenBy(student => student.StudentNumber);

foreach (var student in q20)
{
    Console.WriteLine($"{student.ProgramCode} | {student.StudentNumber} | {student.StudentName} | {student.FirstTermCourses}");
}

record ReadyCourse(string CourseCode, string CourseTitle, decimal CreditHours, int PublishedModules);
record CsInstructor(string FullName, string AcademicTitle, int Sections, int DifferentCourses);