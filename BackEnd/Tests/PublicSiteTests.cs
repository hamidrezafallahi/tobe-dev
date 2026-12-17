using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Public site: course pages, teacher pages, learner reviews (moderated), and the
/// public placement-request form that texts Staff.
/// </summary>
public class PublicSiteTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public PublicSiteTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ───────────────────────────── Courses ─────────────────────────────

    [Fact]
    public async Task Courses_published_profile_is_listed_with_details_teachers_classes_and_fee()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director, "Teacher", "Maryam Karimi");
        var courseId = await CreateCourseAsync(director, "B2");
        await PublishTeacherAsync(director, teacherId, published: true);
        var classId = await CreateClassAsync(director, courseId, teacherId);

        using var fee = AuthedJson(director, HttpMethod.Put, "/api/FeePlans", new
        {
            courseId,
            title = "Tuition",
            amount = 4_500_000m,
            currency = "IRR"
        });
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();

        using var upsert = AuthedJson(director, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile", new
        {
            language = "English",
            shortDescription = "Speak confidently in 12 weeks.",
            description = "Full description of the course.",
            highlights = "Native materials\nSmall classes\nCertificate",
            audience = "Adults",
            imageUrl = "/uploads/course.jpg",
            teachingModes = new[] { "Online", "Group" },
            isPublished = true,
            sortOrder = 1
        });
        var upsertRes = await _client.SendAsync(upsert);
        Assert.Equal(HttpStatusCode.OK, upsertRes.StatusCode);

        var list = await GetAnonAsync("/api/PublicCourses");
        var card = list.GetProperty("data").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == courseId);
        Assert.Equal("English", card.GetProperty("language").GetString());
        Assert.Equal("B2", card.GetProperty("levelCode").GetString());
        Assert.Equal(new[] { "Online", "Group" }, Strings(card.GetProperty("teachingModes")));
        Assert.Equal(1, card.GetProperty("openClassCount").GetInt32());
        Assert.Equal(4_500_000m, card.GetProperty("feeAmount").GetDecimal());

        var filtered = await GetAnonAsync("/api/PublicCourses?language=French");
        Assert.DoesNotContain(filtered.GetProperty("data").EnumerateArray(), c => c.GetProperty("id").GetInt32() == courseId);

        var detail = (await GetAnonAsync($"/api/PublicCourses/{courseId}")).GetProperty("data");
        Assert.Equal(3, detail.GetProperty("highlights").GetArrayLength());
        Assert.Equal("Adults", detail.GetProperty("audience").GetString());
        var teacher = detail.GetProperty("teachers").EnumerateArray().Single();
        Assert.Equal("Maryam Karimi", teacher.GetProperty("fullName").GetString());
        var cls = detail.GetProperty("openClasses").EnumerateArray().Single();
        Assert.Equal(classId, cls.GetProperty("id").GetInt32());
        Assert.Equal("Maryam Karimi", cls.GetProperty("teacherName").GetString());
    }

    [Fact]
    public async Task Courses_unpublished_or_inactive_are_hidden_from_public()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var courseId = await CreateCourseAsync(director, "A1");
        await UpsertCourseProfileAsync(director, courseId, published: false);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicCourses/{courseId}")).StatusCode);
        var list = await GetAnonAsync("/api/PublicCourses");
        Assert.DoesNotContain(list.GetProperty("data").EnumerateArray(), c => c.GetProperty("id").GetInt32() == courseId);

        await UpsertCourseProfileAsync(director, courseId, published: true);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/PublicCourses/{courseId}")).StatusCode);

        // Deactivating the catalog course hides it even if the public profile is published.
        using var deactivate = AuthedJson(director, HttpMethod.Put, $"/api/Courses/{courseId}", new
        {
            name = $"Course {courseId}",
            levelCode = "A1",
            defaultCapacity = 8,
            defaultSessionCount = 16,
            defaultDurationMinutes = 90,
            syllabusSummary = (string?)null,
            isActive = false
        });
        (await _client.SendAsync(deactivate)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicCourses/{courseId}")).StatusCode);
    }

    [Fact]
    public async Task Courses_profile_editing_is_staff_only_and_validated()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var student = await LoginAsync("student@institute.local", Pw);
        var courseId = await CreateCourseAsync(director, "A2");

        using var asStudent = AuthedJson(student, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile",
            new { language = "English", isPublished = true });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(asStudent)).StatusCode);

        var anon = await _client.PutAsJsonAsync($"/api/PublicCourses/{courseId}/profile", new { language = "English", isPublished = true });
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        using var badMode = AuthedJson(director, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile",
            new { language = "English", teachingModes = new[] { "Telepathy" }, isPublished = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badMode)).StatusCode);

        using var badUrl = AuthedJson(director, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile",
            new { language = "English", imageUrl = "javascript:alert(1)", isPublished = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badUrl)).StatusCode);

        using var noLanguage = AuthedJson(director, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile",
            new { language = "", isPublished = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(noLanguage)).StatusCode);

        var admin = await GetAuthedAsync(director, "/api/PublicCourses/admin");
        Assert.Contains(admin.GetProperty("data").EnumerateArray(), c => c.GetProperty("courseId").GetInt32() == courseId);
    }

    [Fact]
    public async Task Public_program_uses_class_level_plan_and_effective_fee_without_publishing_legacy_content()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var student = await LoginAsync("student@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director, "Teacher", "Public Program Teacher");
        var teacherProfileId = await PublishTeacherAsync(director, teacherId, true);
        var code = $"PP{Guid.NewGuid():N}"[..12];
        async Task<JsonElement> Send(HttpMethod method, string url, object body)
        {
            using var req = AuthedJson(director, method, url, body);
            var response = await _client.SendAsync(req);
            response.EnsureSuccessStatusCode();
            return Data(await response.Content.ReadAsStringAsync());
        }
        var pid = (await Send(HttpMethod.Post, "/api/Programs", new { name = code, code, description = "Internal only" })).GetProperty("id").GetInt32();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var termId = (await Send(HttpMethod.Post, "/api/Terms", new { name = code, code, startDate = today, endDate = today.AddDays(60) })).GetProperty("id").GetInt32();
        async Task<int> Class(string level, string format = "Group", int capacity = 8, int? teacher = null)
            => (await Send(HttpMethod.Post, "/api/Classes", new
            {
                title = code + level + format, programId = pid, termId, level, format, capacity,
                teacherUserId = teacher ?? teacherId, plannedSessionCount = level == "A1" ? 16 : 24,
                sessionDurationMinutes = level == "A1" ? 60 : 90, syllabusSummary = "Class syllabus " + level
            })).GetProperty("id").GetInt32();
        var a = await Class("A1");
        var b = await Class("A2");
        var privateClass = await Class("B1", "Private", 1);
        var full = await Class("B2", capacity: 1);
        var (studentId, _) = await CreateUserAsync(director, "Student", "Full Class Student");
        await Send(HttpMethod.Post, $"/api/Classes/{full}/enroll", new { studentUserId = studentId });
        var legacyCourse = (await Send(HttpMethod.Post, "/api/Courses", new { programId = pid, name = code + " legacy", levelCode = "C1", defaultCapacity = 8, defaultDurationMinutes = 90 })).GetProperty("id").GetInt32();
        var legacyClass = (await Send(HttpMethod.Post, $"/api/Courses/{legacyCourse}/classes", new { termId, teacherUserId = teacherId })).GetProperty("id").GetInt32();
        // Use materialized occurrences to exercise the actual anonymous weekly schedule.
        var starts = today.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc).AddDays(1);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var id in new[] { a, b, full, privateClass, legacyClass })
                db.ClassSessionOccurrences.Add(ClassSessionOccurrence.Create(id, starts, starts.AddHours(1), 1));
            var cancelled = ClassSessionOccurrence.Create(a, starts.AddHours(3), starts.AddHours(4), 2);
            cancelled.Cancel();
            db.ClassSessionOccurrences.Add(cancelled);
            await db.SaveChangesAsync();
        }
        async Task<JsonElement[]> Schedule() => (await GetAnonAsync($"/api/PublicSchedule?from={today:yyyy-MM-dd}"))
            .GetProperty("data").GetProperty("items").EnumerateArray().ToArray();
        Assert.DoesNotContain(await Schedule(), x => new[] { a, b, full, privateClass, legacyClass }.Contains(x.GetProperty("classId").GetInt32()));
        await Send(HttpMethod.Put, "/api/FeePlans", new { programId = pid, title = "Default", amount = 1000000m });
        await Send(HttpMethod.Put, "/api/FeePlans", new { programId = pid, termId, title = "Term", amount = 1200000m });
        await Send(HttpMethod.Put, "/api/FeePlans", new { classId = b, title = "Free override", amount = 0m });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicPrograms/{pid}")).StatusCode);
        async Task<HttpResponseMessage> Request(int? classId, string language = "English") => await _client.PostAsJsonAsync("/api/PlacementRequests", new
{
    firstName = "Program",
    lastName = "Applicant",
    phone = "09123456789",
    age = 20,
    language,
    currentLevel = "A1",
    preferredMode = "Group",
    requestedClassId = classId,
    phoneCountryCode = "IR"
});
        Assert.Equal(HttpStatusCode.Conflict, (await Request(a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicPrograms/classes/{a}/placement")).StatusCode);
        var profile = new { language = "English", description = "Public only", highlights = "One\nTwo", imageUrl = "/uploads/program.jpg", isPublished = true };
        using var denied = AuthedJson(student, HttpMethod.Put, $"/api/PublicPrograms/{pid}/profile", profile);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(denied)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/PublicPrograms/admin")).StatusCode);
        using var badImage = AuthedJson(director, HttpMethod.Put, $"/api/PublicPrograms/{pid}/profile",
            new { language = "English", imageUrl = "javascript:alert(1)", isPublished = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badImage)).StatusCode);
        await Send(HttpMethod.Put, $"/api/PublicPrograms/{pid}/profile", profile);
        var card = (await GetAnonAsync("/api/PublicPrograms?level=a1")).GetProperty("data").EnumerateArray().Single(x => x.GetProperty("id").GetInt32() == pid);
        Assert.Equal(new[] { "A1", "A2" }, Strings(card.GetProperty("levels")));
        Assert.Equal(2, card.GetProperty("openClassCount").GetInt32());
        var excluded = (await GetAnonAsync("/api/PublicPrograms?level=B1")).GetProperty("data");
        Assert.DoesNotContain(excluded.EnumerateArray(), x => x.GetProperty("id").GetInt32() == pid);
        var detail = (await GetAnonAsync($"/api/PublicPrograms/{pid}")).GetProperty("data");
        Assert.Equal("Public only", detail.GetProperty("description").GetString());
        Assert.DoesNotContain("Internal only", detail.GetRawText());
        Assert.Equal(2, detail.GetProperty("highlights").GetArrayLength());
        var classes = detail.GetProperty("openClasses").EnumerateArray().ToArray();
        Assert.Equal(2, classes.Length);
        var first = classes.Single(x => x.GetProperty("id").GetInt32() == a);
        var second = classes.Single(x => x.GetProperty("id").GetInt32() == b);
        Assert.Equal(16, first.GetProperty("sessionCount").GetInt32());
        Assert.Equal(60, first.GetProperty("durationMinutes").GetInt32());
        Assert.Equal("Class syllabus A1", first.GetProperty("syllabusSummary").GetString());
        Assert.Equal(1200000m, first.GetProperty("feeAmount").GetDecimal());
        Assert.Equal(0m, second.GetProperty("feeAmount").GetDecimal());
        Assert.Equal("Public Program Teacher", first.GetProperty("teacherName").GetString());
        Assert.Equal(teacherProfileId, first.GetProperty("teacherProfileId").GetInt32());
        var timetable = await Schedule();
        var offering = timetable.Single(x => x.GetProperty("classId").GetInt32() == a);
        Assert.Equal(pid, offering.GetProperty("programId").GetInt32());
        Assert.Equal(code, offering.GetProperty("programName").GetString());
        Assert.Equal(0, timetable.Single(x => x.GetProperty("classId").GetInt32() == full).GetProperty("seatsLeft").GetInt32());
        Assert.DoesNotContain(timetable, x => new[] { privateClass, legacyClass }.Contains(x.GetProperty("classId").GetInt32()));
        var choice = (await GetAnonAsync($"/api/PublicPrograms/classes/{a}/placement")).GetProperty("data");
        Assert.Equal(pid, choice.GetProperty("programId").GetInt32());
        Assert.Equal("English", choice.GetProperty("language").GetString());
        Assert.Equal("A1", choice.GetProperty("level").GetString());
        foreach (var unavailable in new[] { privateClass, full, legacyClass, int.MaxValue, 0 })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicPrograms/classes/{unavailable}/placement")).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Request(unavailable)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Request(a, "German")).StatusCode);
        var sent = await Request(a);
        sent.EnsureSuccessStatusCode();
        var requestId = Data(await sent.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        var requestRow = (await GetAuthedAsync(director, $"/api/PlacementRequests?id={requestId}")).GetProperty("data").GetProperty("items")[0];
        Assert.Equal(a, requestRow.GetProperty("requestedClassId").GetInt32());
        Assert.Equal(pid, requestRow.GetProperty("requestedProgramId").GetInt32());
        Assert.Equal(code, requestRow.GetProperty("requestedProgramName").GetString());
        Assert.Equal("A1", requestRow.GetProperty("currentLevel").GetString());
        var after = (await GetAnonAsync($"/api/PublicPrograms/classes/{a}/placement")).GetProperty("data");
        Assert.Equal(choice.GetProperty("seatsLeft").GetInt32(), after.GetProperty("seatsLeft").GetInt32());
        var teacherDetail = (await GetAnonAsync($"/api/Teachers/{teacherProfileId}")).GetProperty("data");
        var teacherClasses = teacherDetail.GetProperty("openClasses").EnumerateArray().ToArray();
        Assert.Contains(teacherClasses, c => c.GetProperty("id").GetInt32() == a && c.GetProperty("programId").GetInt32() == pid);
        Assert.DoesNotContain(teacherClasses, c => new[] { privateClass, full, legacyClass }.Contains(c.GetProperty("id").GetInt32()));
        (await Request(null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicCourses/{legacyCourse}")).StatusCode);
        await Send(HttpMethod.Put, $"/api/PublicPrograms/{pid}/profile", new { language = "English", isPublished = false });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/PublicPrograms/{pid}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Request(a)).StatusCode);
        Assert.DoesNotContain(await Schedule(), x => x.GetProperty("classId").GetInt32() == a);
        var hiddenTeacher = (await GetAnonAsync($"/api/Teachers/{teacherProfileId}")).GetProperty("data");
        Assert.DoesNotContain(hiddenTeacher.GetProperty("openClasses").EnumerateArray(), c => c.GetProperty("id").GetInt32() == a);
    }

    // ───────────────────────────── Teachers ─────────────────────────────

    [Fact]
    public async Task Teachers_published_profile_shows_languages_levels_modes_and_courses()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director, "Teacher", "Reza Moradi");
        var courseId = await CreateCourseAsync(director, "B1");
        await UpsertCourseProfileAsync(director, courseId, published: true);
        await CreateClassAsync(director, courseId, teacherId);

        using var upsert = AuthedJson(director, HttpMethod.Put, $"/api/Teachers/admin/{teacherId}", new
        {
            headline = "IELTS & conversation teacher",
            bio = "Ten years of teaching.",
            teachingStyle = "Communicative, task-based.",
            photoUrl = "https://cdn.example.com/reza.jpg",
            yearsOfExperience = 10,
            teachingModes = new[] { "Online", "Private", "SemiPrivate" },
            languages = new object[]
            {
                new { language = "English", levels = new[] { "B2", "A1", "C1", "b1" } },
                new { language = "German", levels = new[] { "A1", "A2" } }
            },
            isPublished = true,
            sortOrder = 0
        });
        var upsertRes = await _client.SendAsync(upsert);
        Assert.Equal(HttpStatusCode.OK, upsertRes.StatusCode);
        var profileId = Data(await upsertRes.Content.ReadAsStringAsync()).GetProperty("profileId").GetInt32();

        var list = await GetAnonAsync("/api/Teachers");
        var card = list.GetProperty("data").EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == profileId);
        Assert.Equal("Reza Moradi", card.GetProperty("fullName").GetString());
        Assert.Equal(new[] { "Online", "Private", "SemiPrivate" }, Strings(card.GetProperty("teachingModes")));

        var german = await GetAnonAsync("/api/Teachers?language=German");
        Assert.Contains(german.GetProperty("data").EnumerateArray(), t => t.GetProperty("id").GetInt32() == profileId);
        var french = await GetAnonAsync("/api/Teachers?language=French");
        Assert.DoesNotContain(french.GetProperty("data").EnumerateArray(), t => t.GetProperty("id").GetInt32() == profileId);

        var detail = (await GetAnonAsync($"/api/Teachers/{profileId}")).GetProperty("data");
        Assert.Equal(10, detail.GetProperty("yearsOfExperience").GetInt32());
        Assert.Equal("Communicative, task-based.", detail.GetProperty("teachingStyle").GetString());
        var languages = detail.GetProperty("languages").EnumerateArray().ToList();
        Assert.Equal(2, languages.Count);
        var english = languages.Single(l => l.GetProperty("language").GetString() == "English");
        // Levels are normalized to CEFR codes and returned in CEFR order.
        Assert.Equal(new[] { "A1", "B1", "B2", "C1" }, Strings(english.GetProperty("levels")));
        var course = detail.GetProperty("courses").EnumerateArray().Single();
        Assert.Equal(courseId, course.GetProperty("courseId").GetInt32());
        Assert.True(course.GetProperty("isPublicCourse").GetBoolean());
        Assert.Equal(0, detail.GetProperty("rating").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Teachers_unpublished_hidden_and_profile_only_for_teacher_role()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director, "Teacher", "Hidden Teacher");
        var profileId = await PublishTeacherAsync(director, teacherId, published: false);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/Teachers/{profileId}")).StatusCode);

        var (studentId, _) = await CreateUserAsync(director, "Student", "Not A Teacher");
        using var forStudent = AuthedJson(director, HttpMethod.Put, $"/api/Teachers/admin/{studentId}",
            new { isPublished = true });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(forStudent)).StatusCode);

        using var badLevel = AuthedJson(director, HttpMethod.Put, $"/api/Teachers/admin/{teacherId}", new
        {
            isPublished = true,
            languages = new[] { new { language = "English", levels = new[] { "Z9" } } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badLevel)).StatusCode);

        var teacherToken = await LoginAsync("teacher@institute.local", Pw);
        using var asTeacher = AuthedJson(teacherToken, HttpMethod.Put, $"/api/Teachers/admin/{teacherId}",
            new { isPublished = true });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(asTeacher)).StatusCode);

        var admin = await GetAuthedAsync(director, "/api/Teachers/admin");
        Assert.Contains(admin.GetProperty("data").EnumerateArray(), t => t.GetProperty("userId").GetInt32() == teacherId);
    }

    // ───────────────────────────── Reviews ─────────────────────────────

    [Fact]
    public async Task Reviews_teacher_review_needs_class_with_teacher_and_shows_only_after_approval()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director, "Teacher", "Leila Rahimi");
        var profileId = await PublishTeacherAsync(director, teacherId, published: true);
        var courseId = await CreateCourseAsync(director, "A2");
        var classId = await CreateClassAsync(director, courseId, teacherId);

        var (studentId, studentEmail) = await CreateUserAsync(director, "Student", "Sara Ahmadi");
        var student = await LoginAsync(studentEmail, "Student#12345");
        var (_, outsiderEmail) = await CreateUserAsync(director, "Student", "Outside Learner");
        var outsider = await LoginAsync(outsiderEmail, "Student#12345");

        // Not enrolled yet → cannot review this teacher.
        var before = (await GetAuthedAsync(student, $"/api/Reviews/eligibility?teacherProfileId={profileId}")).GetProperty("data");
        Assert.False(before.GetProperty("canReview").GetBoolean());
        using var early = AuthedJson(student, HttpMethod.Post, "/api/Reviews",
            new { teacherProfileId = profileId, rating = 5, comment = "Great teacher!" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(early)).StatusCode);

        using var enroll = AuthedJson(director, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId = studentId });
        (await _client.SendAsync(enroll)).EnsureSuccessStatusCode();

        var after = (await GetAuthedAsync(student, $"/api/Reviews/eligibility?teacherProfileId={profileId}")).GetProperty("data");
        Assert.True(after.GetProperty("canReview").GetBoolean());

        using var submit = AuthedJson(student, HttpMethod.Post, "/api/Reviews",
            new { teacherProfileId = profileId, rating = 4, comment = "Clear explanations and patient." });
        var submitRes = await _client.SendAsync(submit);
        Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);
        var mine = Data(await submitRes.Content.ReadAsStringAsync());
        Assert.Equal("Pending", mine.GetProperty("status").GetString());
        var reviewId = mine.GetProperty("id").GetInt32();

        // Pending → not public.
        var pendingDetail = (await GetAnonAsync($"/api/Teachers/{profileId}")).GetProperty("data");
        Assert.Equal(0, pendingDetail.GetProperty("reviews").GetArrayLength());

        // Outsider (never in this teacher's class) is rejected.
        using var outsiderReview = AuthedJson(outsider, HttpMethod.Post, "/api/Reviews",
            new { teacherProfileId = profileId, rating = 1, comment = "Never met them." });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(outsiderReview)).StatusCode);

        // Students cannot moderate.
        using var selfApprove = AuthedJson(student, HttpMethod.Post, $"/api/Reviews/{reviewId}/approve", new { });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(selfApprove)).StatusCode);

        var pendingAdmin = await GetAuthedAsync(director, "/api/Reviews/admin?status=Pending");
        var adminRow = pendingAdmin.GetProperty("data").EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == reviewId);
        Assert.Equal("Leila Rahimi", adminRow.GetProperty("teacherName").GetString());
        Assert.Equal("Sara Ahmadi", adminRow.GetProperty("authorFullName").GetString());
        var page = (await GetAuthedAsync(director, "/api/Reviews/admin/page?status=Pending&target=Teacher&q=sara%20ahmadi&page=1&pageSize=1")).GetProperty("data");
        Assert.Equal(reviewId, page.GetProperty("records")[0].GetProperty("id").GetInt32());
        Assert.True(page.GetProperty("targetCounts").GetProperty("Teacher").GetInt32() >= 1);

        using var approve = AuthedJson(director, HttpMethod.Post, $"/api/Reviews/{reviewId}/approve", new { });
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(approve)).StatusCode);

        var detail = (await GetAnonAsync($"/api/Teachers/{profileId}")).GetProperty("data");
        var publicReview = detail.GetProperty("reviews").EnumerateArray().Single();
        Assert.Equal(4, publicReview.GetProperty("rating").GetInt32());
        Assert.Equal("Sara A.", publicReview.GetProperty("authorName").GetString()); // no full name in public
        Assert.Equal(4.0, detail.GetProperty("rating").GetProperty("average").GetDouble());
        Assert.Equal(1, detail.GetProperty("rating").GetProperty("count").GetInt32());

        var cards = await GetAnonAsync("/api/Teachers");
        var card = cards.GetProperty("data").EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == profileId);
        Assert.Equal(1, card.GetProperty("rating").GetProperty("count").GetInt32());

        // Editing an approved review sends it back to moderation (one review per learner per teacher).
        using var edit = AuthedJson(student, HttpMethod.Post, "/api/Reviews",
            new { teacherProfileId = profileId, rating = 5, comment = "Even better after the second term." });
        var editRes = Data(await (await _client.SendAsync(edit)).Content.ReadAsStringAsync());
        Assert.Equal(reviewId, editRes.GetProperty("id").GetInt32());
        Assert.Equal("Pending", editRes.GetProperty("status").GetString());
        var afterEdit = (await GetAnonAsync($"/api/Teachers/{profileId}")).GetProperty("data");
        Assert.Equal(0, afterEdit.GetProperty("reviews").GetArrayLength());
    }

    [Fact]
    public async Task Reviews_institute_review_by_student_rejected_ones_stay_hidden_and_validation()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (_, e1) = await CreateUserAsync(director, "Student", "Ali Nouri");
        var (_, e2) = await CreateUserAsync(director, "Student", "Spam Bot");
        var s1 = await LoginAsync(e1, "Student#12345");
        var s2 = await LoginAsync(e2, "Student#12345");

        using var good = AuthedJson(s1, HttpMethod.Post, "/api/Reviews", new { rating = 5, comment = "Excellent institute, friendly staff." });
        var goodId = Data(await (await _client.SendAsync(good)).Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
        using var bad = AuthedJson(s2, HttpMethod.Post, "/api/Reviews", new { rating = 1, comment = "Buy cheap followers now!!!" });
        var badId = Data(await (await _client.SendAsync(bad)).Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        using var approve = AuthedJson(director, HttpMethod.Post, $"/api/Reviews/{goodId}/approve", new { });
        (await _client.SendAsync(approve)).EnsureSuccessStatusCode();
        using var reject = AuthedJson(director, HttpMethod.Post, $"/api/Reviews/{badId}/reject", new { note = "spam" });
        (await _client.SendAsync(reject)).EnsureSuccessStatusCode();

        var institute = (await GetAnonAsync("/api/Reviews/institute")).GetProperty("data");
        var ids = institute.GetProperty("reviews").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).ToList();
        Assert.Contains(goodId, ids);
        Assert.DoesNotContain(badId, ids);

        var mine = (await GetAuthedAsync(s2, "/api/Reviews/eligibility")).GetProperty("data");
        Assert.Equal("Rejected", mine.GetProperty("existing").GetProperty("status").GetString());
        Assert.Equal("spam", mine.GetProperty("existing").GetProperty("moderationNote").GetString());

        // Validation and roles.
        using var outOfRange = AuthedJson(s1, HttpMethod.Post, "/api/Reviews", new { rating = 6, comment = "Too many stars" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(outOfRange)).StatusCode);
        using var empty = AuthedJson(s1, HttpMethod.Post, "/api/Reviews", new { rating = 3, comment = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(empty)).StatusCode);

        var teacher = await LoginAsync("teacher@institute.local", Pw);
        using var byTeacher = AuthedJson(teacher, HttpMethod.Post, "/api/Reviews", new { rating = 5, comment = "I love my own institute" });
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(byTeacher)).StatusCode);

        var anon = await _client.PostAsJsonAsync("/api/Reviews", new { rating = 5, comment = "Anonymous praise" });
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
    }

    // ─────────────────────────── Placement requests ───────────────────────────

    [Fact]
    public async Task Placement_request_is_saved_and_texts_staff_number_then_staff_can_list_and_update()
    {
        var before = _factory.SmsSender.Sent.Count;
        var res = await _client.PostAsJsonAsync("/api/PlacementRequests", new
{
    firstName = "Niloofar",
    lastName = "Jafari",
    phone = "+98 912 345 6789",
    age = 27,
    language = "English",
    currentLevel = "A2",
    preferredMode = "SemiPrivate",
    preferredTime = "Evenings",
    notes = "IELTS goal",
    email = "Nilo@Example.com",
    phoneCountryCode = "IR"
});
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var id = Data(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        var sent = _factory.SmsSender.Sent.Skip(before).ToList();
        var sms = Assert.Single(sent);
        Assert.Contains("09121111111", sms.Receptors);
        Assert.Contains("Niloofar Jafari", sms.Text);
        Assert.Contains("27", sms.Text);
        Assert.Contains("English", sms.Text);
        Assert.Contains("09123456789", sms.Text);

        var staff = await LoginAsync("staff@institute.local", Pw);
        var list = (await GetAuthedAsync(staff, "/api/PlacementRequests")).GetProperty("data");
        var first = list.GetProperty("items").EnumerateArray().First();
        Assert.Equal(id, first.GetProperty("id").GetInt32()); // newest first
        Assert.Equal("09123456789", first.GetProperty("phone").GetString());
        Assert.Equal("nilo@example.com", first.GetProperty("email").GetString());
        Assert.Equal("SemiPrivate", first.GetProperty("preferredMode").GetString());
        Assert.Equal("New", first.GetProperty("status").GetString());
        Assert.Equal("Sent", first.GetProperty("smsStatus").GetString());
        Assert.True(list.GetProperty("newCount").GetInt32() >= 1);
        var page = (await GetAuthedAsync(staff, "/api/PlacementRequests?search=Jafari&page=1&take=1")).GetProperty("data");
        Assert.Equal(id, page.GetProperty("items")[0].GetProperty("id").GetInt32());
        Assert.Equal(1, page.GetProperty("pageSize").GetInt32());
        Assert.True(page.GetProperty("statusCounts").GetProperty("New").GetInt32() >= 1);

        using var update = AuthedJson(staff, HttpMethod.Put, $"/api/PlacementRequests/{id}/status",
            new { status = "Contacted", staffNote = "Called; test on Saturday" });
        var updated = Data(await (await _client.SendAsync(update)).Content.ReadAsStringAsync());
        Assert.Equal("Contacted", updated.GetProperty("status").GetString());

        var contacted = (await GetAuthedAsync(staff, "/api/PlacementRequests?status=Contacted")).GetProperty("data");
        Assert.Contains(contacted.GetProperty("items").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);
        var search = (await GetAuthedAsync(staff, "/api/PlacementRequests?search=Jafari")).GetProperty("data");
        Assert.Contains(search.GetProperty("items").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);

        using var badStatus = AuthedJson(staff, HttpMethod.Put, $"/api/PlacementRequests/{id}/status", new { status = "Lost" });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(badStatus)).StatusCode);
    }

    [Fact]
    public async Task Placement_request_accepts_persian_digits_and_any_mode()
    {
        var res = await _client.PostAsJsonAsync("/api/PlacementRequests", new
{
    firstName = "مهسا",
    lastName = "کریمی",
    phone = "۰۹۱۲۱۱۱۲۲۳۳",
    age = 16,
    language = "آلمانی",
    preferredMode = "Any",
    phoneCountryCode = "IR"
});
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var director = await LoginAsync("director@institute.local", Pw);
        var list = (await GetAuthedAsync(director, "/api/PlacementRequests?search=09121112233")).GetProperty("data");
        var row = list.GetProperty("items").EnumerateArray().Single();
        Assert.Equal("Any", row.GetProperty("preferredMode").GetString());
        Assert.Equal("آلمانی", row.GetProperty("language").GetString());
    }

    [Fact]
    public async Task Placement_request_is_kept_when_sms_fails()
    {
        _factory.SmsSender.FailWith = "credit exhausted";
        try
        {
            var res = await _client.PostAsJsonAsync("/api/PlacementRequests", new
{
    firstName = "Kian",
    lastName = "Sadeghi",
    phone = "09350000000",
    age = 30,
    language = "French",
    preferredMode = "Online",
    phoneCountryCode = "IR"
});
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var id = Data(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

            var director = await LoginAsync("director@institute.local", Pw);
            var list = (await GetAuthedAsync(director, "/api/PlacementRequests?search=09350000000")).GetProperty("data");
            var row = list.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == id);
            Assert.Equal("Failed", row.GetProperty("smsStatus").GetString());
            Assert.Equal("credit_exhausted", row.GetProperty("smsErrorCode").GetString());
        }
        finally
        {
            _factory.SmsSender.FailWith = null;
        }
    }

    [Theory]
    [InlineData("+1 (202) 555-0123", "+12025550123")]
    [InlineData("۰۰۳۷۴ ۷۷ ۱۲۳۴۵۶", "+37477123456")]
    [InlineData("+49 151 23456789", "+4915123456789")]
    public async Task Placement_request_accepts_international_contact_numbers(string input, string canonical)
    {
        using var response = await _client.PostAsJsonAsync("/api/PlacementRequests", new
{
    firstName = "Global",
    lastName = "Fixture",
    phone = input,
    age = 20,
    language = "English",
    phoneCountryCode = "IR"
});
        response.EnsureSuccessStatusCode();
        using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id=document.RootElement.GetProperty("data").GetProperty("id").GetInt32();
        var director=await LoginAsync("director@institute.local",Pw);
        var list=(await GetAuthedAsync(director,"/api/PlacementRequests")).GetProperty("data");
        var row=list.GetProperty("items").EnumerateArray().Single(r=>r.GetProperty("id").GetInt32()==id);
        Assert.Equal(canonical,row.GetProperty("phone").GetString());
    }

    [Fact]
    public async Task Placement_request_validation_and_list_access()
    {
        async Task<HttpStatusCode> Post(object body) => (await _client.PostAsJsonAsync("/api/PlacementRequests", body)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Post(new
{
    firstName = "A",
    lastName = "B",
    phone = "12345",
    age = 20,
    language = "English",
    phoneCountryCode = "IR"
}));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new
{
    firstName = "",
    lastName = "B",
    phone = "09121234567",
    age = 20,
    language = "English",
    phoneCountryCode = "IR"
}));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new
{
    firstName = "A",
    lastName = "B",
    phone = "09121234567",
    age = 2,
    language = "English",
    phoneCountryCode = "IR"
}));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new
{
    firstName = "A",
    lastName = "B",
    phone = "09121234567",
    age = 20,
    language = "",
    phoneCountryCode = "IR"
}));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new
{
    firstName = "A",
    lastName = "B",
    phone = "09121234567",
    age = 20,
    language = "English",
    preferredMode = "Hybrid",
    phoneCountryCode = "IR"
}));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/PlacementRequests")).StatusCode);
        var student = await LoginAsync("student@institute.local", Pw);
        using var asStudent = new HttpRequestMessage(HttpMethod.Get, "/api/PlacementRequests");
        asStudent.Headers.Authorization = new AuthenticationHeaderValue("Bearer", student);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(asStudent)).StatusCode);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        using var asTeacher = new HttpRequestMessage(HttpMethod.Get, "/api/PlacementRequests");
        asTeacher.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(asTeacher)).StatusCode);
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private async Task<(int Id, string Email)> CreateUserAsync(string token, string role, string fullName)
    {
        var email = $"ps{Guid.NewGuid():N}"[..14] + "@institute.local";
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Users", new
        {
            isForeignNational = true, username = $"fixture.{Guid.NewGuid():N}",
            email,
            fullName,
            password = role == "Teacher" ? "Teacher#12345" : "Student#12345",
            role
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return (Data(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32(), email);
    }

    private async Task<int> CreateCourseAsync(string token, string level)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        using var createProgram = AuthedJson(token, HttpMethod.Post, "/api/Programs", new
        {
            name = $"Public {suffix}",
            code = $"PB{suffix}"[..8],
            description = "Public site program"
        });
        var programRes = await _client.SendAsync(createProgram);
        programRes.EnsureSuccessStatusCode();
        var programId = Data(await programRes.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        using var createCourse = AuthedJson(token, HttpMethod.Post, "/api/Courses", new
        {
            programId,
            name = $"Course {suffix}",
            levelCode = level,
            defaultCapacity = 8,
            defaultSessionCount = 16,
            defaultDurationMinutes = 90
        });
        var courseRes = await _client.SendAsync(createCourse);
        courseRes.EnsureSuccessStatusCode();
        var id = Data(await courseRes.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();

        // Keep course name predictable for the deactivate test.
        using var rename = AuthedJson(token, HttpMethod.Put, $"/api/Courses/{id}", new
        {
            name = $"Course {id}",
            levelCode = level,
            defaultCapacity = 8,
            defaultSessionCount = 16,
            defaultDurationMinutes = 90,
            syllabusSummary = "Speaking, listening, grammar.",
            isActive = true
        });
        (await _client.SendAsync(rename)).EnsureSuccessStatusCode();
        return id;
    }

    private async Task UpsertCourseProfileAsync(string token, int courseId, bool published)
    {
        using var req = AuthedJson(token, HttpMethod.Put, $"/api/PublicCourses/{courseId}/profile", new
        {
            language = "English",
            shortDescription = "Short",
            teachingModes = new[] { "Group" },
            isPublished = published
        });
        (await _client.SendAsync(req)).EnsureSuccessStatusCode();
    }

    private async Task<int> CreateClassAsync(string token, int courseId, int teacherUserId)
    {
        var terms = await GetAuthedAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data").EnumerateArray()
            .First(t => t.GetProperty("status").GetString() != "Closed")
            .GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, $"/api/Courses/{courseId}/classes", new
        {
            termId,
            teacherUserId
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return Data(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private async Task<int> PublishTeacherAsync(string token, int teacherUserId, bool published)
    {
        using var req = AuthedJson(token, HttpMethod.Put, $"/api/Teachers/admin/{teacherUserId}", new
        {
            headline = "Teacher",
            teachingModes = new[] { "Online" },
            languages = new[] { new { language = "English", levels = new[] { "A1", "A2" } } },
            isPublished = published
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return Data(await res.Content.ReadAsStringAsync()).GetProperty("profileId").GetInt32();
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetAnonAsync(string url)
    {
        var res = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private async Task<JsonElement> GetAuthedAsync(string token, string url)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{url} → {(int)res.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static JsonElement Data(string body) =>
        JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();

    private static string[] Strings(JsonElement array) =>
        array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
