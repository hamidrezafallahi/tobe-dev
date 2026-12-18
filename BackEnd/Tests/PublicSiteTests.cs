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
    public async Task Public_course_reads_class_configuration_and_effective_tuition()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var (teacherId, _) = await CreateUserAsync(director,"Teacher","Maryam Karimi");
        var courseId = await CreateCourseAsync(director,"B1");
        await PublishTeacherAsync(director,teacherId,true);
        var classId = await CreateClassAsync(director,courseId,teacherId);
        using var fee = AuthedJson(director,HttpMethod.Put,"/api/FeePlans",new {classId,title="Tuition",amount=4500000m,currency="IRR"});
        (await _client.SendAsync(fee)).EnsureSuccessStatusCode();
        var detail=(await GetAnonAsync($"/api/PublicCourses/{courseId}")).GetProperty("data");
        var cls=detail.GetProperty("openClasses").EnumerateArray().Single();
        Assert.Equal(classId,cls.GetProperty("id").GetInt32());
        Assert.Equal("B1",cls.GetProperty("level").GetString());
        Assert.Equal(4500000m,cls.GetProperty("feeAmount").GetDecimal());
        Assert.Equal("Maryam Karimi",cls.GetProperty("teacherName").GetString());
        using var deactivate=AuthedJson(director,HttpMethod.Put,$"/api/Courses/{courseId}",new {name=$"Course {courseId}",code=$"C{courseId}",description="Description",isActive=false});
        (await _client.SendAsync(deactivate)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/api/PublicCourses/{courseId}")).StatusCode);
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
            firstName = fullName.Split(' ')[0], lastName = string.Join(" ",fullName.Split(' ').Skip(1)), phone = "+12025550123",
            password = role == "Teacher" ? "Teacher#12345" : "Student#12345",
            role
        });
        var res = await _client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return (Data(await res.Content.ReadAsStringAsync()).GetProperty("id").GetInt32(), email);
    }

    private async Task<int> CreateCourseAsync(string token,string level)
    {
        var code=Guid.NewGuid().ToString("N");
        using var request=AuthedJson(token,HttpMethod.Post,"/api/Courses",new {name="Course "+code,code,description="Description"});
        var response=await _client.SendAsync(request);response.EnsureSuccessStatusCode();
        return Data(await response.Content.ReadAsStringAsync()).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateClassAsync(string token, int courseId, int teacherUserId)
    {
        var terms = await GetAuthedAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data").EnumerateArray()
            .First(t => t.GetProperty("status").GetString() != "Closed")
            .GetProperty("id").GetInt32();
        using var req = AuthedJson(token, HttpMethod.Post, "/api/Classes", new { courseId = courseId, title = "Fixture class", level = "B1", capacity = 8, plannedSessionCount = 12, sessionDurationMinutes = 60,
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
