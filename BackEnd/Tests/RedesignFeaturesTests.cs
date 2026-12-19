using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace LanguageInstitute.Tests;

/// <summary>
/// Redesign — backend features behind the new screens: word bank, lesson agenda, lobby/summary/rating,
/// pinned words, polls, breakouts v2, public schedule/library, dashboards, search and grammar practice.
/// </summary>
public class RedesignFeaturesTests : IClassFixture<InstituteApiFactory>
{
    private const string Pw = "ChangeMe!123";
    private const string StudentPw = "Student#12345";
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;

    public RedesignFeaturesTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Word_bank_add_review_stats_and_delete()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var studentId = await CreateStudentAsync(director);
        var token = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        var added = await SendAsync(token, HttpMethod.Post, "/api/WordBank",
            new { word = "Itinerary", meaning = "برنامهٔ سفر", ipa = "/aɪˈtɪn.ər.ər.i/" });
        var wordId = added.GetProperty("data").GetProperty("id").GetInt32();
        Assert.True(added.GetProperty("data").GetProperty("isDue").GetBoolean());

        // Same word again (case-insensitive) is merged, not duplicated.
        await SendAsync(token, HttpMethod.Post, "/api/WordBank", new { word = "itinerary", example = "What is on your itinerary?" });
        var stats = await GetJsonAsync(token, "/api/WordBank/stats");
        Assert.Equal(1, stats.GetProperty("data").GetProperty("total").GetInt32());

        var reviewed = await SendAsync(token, HttpMethod.Post, $"/api/WordBank/{wordId}/review", new { result = "easy" });
        Assert.Equal(2, reviewed.GetProperty("data").GetProperty("box").GetInt32());
        Assert.False(reviewed.GetProperty("data").GetProperty("isDue").GetBoolean());

        var bad = await RawAsync(token, HttpMethod.Post, $"/api/WordBank/{wordId}/review", new { result = "maybe" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var due = await GetJsonAsync(token, "/api/WordBank?due=true");
        Assert.Equal(0, due.GetProperty("data").GetProperty("items").GetArrayLength());

        await SendAsync(token, HttpMethod.Delete, $"/api/WordBank/{wordId}", null);
        stats = await GetJsonAsync(token, "/api/WordBank/stats");
        Assert.Equal(0, stats.GetProperty("data").GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Session_agenda_lobby_pinned_words_summary_and_feedback()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        // A new session starts with the default lesson rhythm.
        var agenda = await GetJsonAsync(teacher, $"/api/LiveSessions/{sessionId}/agenda");
        Assert.Equal(5, agenda.GetProperty("data").GetProperty("steps").GetArrayLength());

        var updated = await SendAsync(teacher, HttpMethod.Put, $"/api/LiveSessions/{sessionId}/agenda", new
        {
            topic = "At the airport",
            steps = new[] { new { title = "Warm-up", minutes = 10 }, new { title = "Travel words", minutes = 20 } }
        });
        Assert.Equal("At the airport", updated.GetProperty("data").GetProperty("topic").GetString());
        Assert.Equal(2, updated.GetProperty("data").GetProperty("steps").GetArrayLength());

        var forbidden = await RawAsync(student, HttpMethod.Put, $"/api/LiveSessions/{sessionId}/agenda",
            new { topic = "x", steps = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        var pinned = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var agendaChanged = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reaction = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var talk = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("WordPinned", p => pinned.TrySetResult(JsonSerializer.SerializeToElement(p)));
        studentHub.On<object>("AgendaChanged", p => agendaChanged.TrySetResult(JsonSerializer.SerializeToElement(p)));
        teacherHub.On<object>("Reaction", p => reaction.TrySetResult(JsonSerializer.SerializeToElement(p)));
        teacherHub.On<object>("TalkTimeUpdated", p => talk.TrySetResult(JsonSerializer.SerializeToElement(p)));

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        var lobby = await GetJsonAsync(student, $"/api/LiveSessions/{sessionId}/lobby");
        Assert.Equal(2, lobby.GetProperty("data").GetProperty("inside").GetArrayLength());
        Assert.Equal("At the airport", lobby.GetProperty("data").GetProperty("agenda").GetProperty("topic").GetString());

        await teacherHub.InvokeAsync("SetAgendaStep", (int?)1);
        var step = await agendaChanged.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(1, step.GetProperty("currentIndex").GetInt32());

        await teacherHub.InvokeAsync("PinWord", "layover", "/ˈleɪ.oʊ.vər/", "noun", "توقف بین دو پرواز", "We had a long layover.");
        var pin = await pinned.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Contains(studentId, pin.GetProperty("autoSavedForUserIds").EnumerateArray().Select(x => x.GetInt32()));

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => studentHub.InvokeAsync("PinWord", "x", null, null, null, null));
        Assert.Contains("teacher", ex.Message, StringComparison.OrdinalIgnoreCase);

        await studentHub.InvokeAsync("SendReaction", "repeat");
        var r = await reaction.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal("repeat", r.GetProperty("kind").GetString());

        await studentHub.InvokeAsync("ReportTalkTime", 12);
        var t = await talk.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(12, t.GetProperty("talkSeconds").GetInt32());

        var words = await GetJsonAsync(student, "/api/WordBank");
        Assert.Contains(words.GetProperty("data").GetProperty("items").EnumerateArray(),
            w => w.GetProperty("word").GetString() == "layover");

        await studentHub.InvokeAsync("LeaveRoom");
        await teacherHub.InvokeAsync("LeaveRoom");

        var summary = await GetJsonAsync(student, $"/api/LiveSessions/{sessionId}/summary");
        var data = summary.GetProperty("data");
        Assert.Equal(1, data.GetProperty("words").GetArrayLength());
        Assert.Equal(1, data.GetProperty("wordsSaved").GetInt32());

        var fb = await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{sessionId}/feedback",
            new { rating = 5, tags = new[] { "av-good", "groups-useful" }, comment = "عالی" });
        Assert.Equal(5, fb.GetProperty("data").GetProperty("rating").GetInt32());

        var report = await GetJsonAsync(teacher, $"/api/LiveSessions/{sessionId}/feedback");
        Assert.Equal(1, report.GetProperty("data").GetProperty("count").GetInt32());

        var inbox = (await GetJsonAsync(director, "/api/SessionFeedback?pageSize=100"))
            .GetProperty("data").GetProperty("records");
        var saved = Assert.Single(inbox.EnumerateArray(), row => row.GetProperty("sessionId").GetInt32() == sessionId);
        Assert.Equal(5, saved.GetProperty("rating").GetInt32());
        Assert.Equal("عالی", saved.GetProperty("comment").GetString());
        Assert.Equal("av-good", saved.GetProperty("tags")[0].GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await RawAsync(student, HttpMethod.Get, "/api/SessionFeedback", null)).StatusCode);
    }

    [Fact]
    public async Task Midcourse_survey_notifies_enrolled_students_and_keeps_individual_answers_from_teachers()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var classId = await CreateClassAsync(director, await FindUserIdAsync(director, "Teacher"));
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);
        var outsiderId = await CreateStudentAsync(director);
        var outsider = await LoginAsync(await StudentEmailAsync(director, outsiderId), StudentPw);
        var path = $"/api/MidcourseSurveys/{classId}";

        async Task<int> AddQuestion(string prompt, string kind)
        {
            var data = await SendAsync(director, HttpMethod.Post, "/api/MidcourseSurveys/questions", new { prompt, kind });
            return data.GetProperty("data").GetProperty("id").GetInt32();
        }

        var written = await AddQuestion("What could improve?", "Text");
        var score = await AddQuestion("Rate the course.", "Score");
        var bank = (await GetJsonAsync(director, "/api/MidcourseSurveys/questions?pageSize=1")).GetProperty("data");
        Assert.Equal(score, bank.GetProperty("records")[0].GetProperty("id").GetInt32());
        await SendAsync(director, HttpMethod.Put, path + "/configuration",
            new { questionIds = new[] { written, score }, required = true });
        Assert.Equal(HttpStatusCode.Conflict, (await RawAsync(student, HttpMethod.Get, path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RawAsync(outsider, HttpMethod.Get, path, null)).StatusCode);

        var occurrences = await TestOccurrenceHelper.CreateOccurrenceBatchAsync(_client, teacher, classId, 7);
        for (var index = 0; index < 6; index++)
        {
            var session = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(_client, teacher, classId, occurrences[index]);
            await SendAsync(teacher, HttpMethod.Post, $"/api/LiveSessions/{session}/close", null);
            if (index == 4)
                Assert.Equal(HttpStatusCode.Conflict, (await RawAsync(student, HttpMethod.Get, path, null)).StatusCode);
        }
        bool IsSurveyNotification(JsonElement notice) => notice.GetProperty("templateKey").GetString() == "class.midcourseSurvey";
        var notices = (await GetJsonAsync(student, "/api/Notifications/mine")).GetProperty("data").GetProperty("items");
        Assert.Single(notices.EnumerateArray(), IsSurveyNotification);
        var otherNotices = (await GetJsonAsync(outsider, "/api/Notifications/mine")).GetProperty("data").GetProperty("items");
        Assert.DoesNotContain(otherNotices.EnumerateArray(), IsSurveyNotification);

        var next = await TestOccurrenceHelper.OpenLiveSessionForOccurrenceAsync(_client, teacher, classId, occurrences[6]);
        await SendAsync(director, HttpMethod.Put, path + "/configuration",
            new { questionIds = new[] { written, score }, required = false });
        var optional = (await GetJsonAsync(student, $"/api/LiveSessions/{next}/lobby")).GetProperty("data");
        Assert.False(optional.GetProperty("midcourseSurveyRequired").GetBoolean());
        await SendAsync(director, HttpMethod.Put, path + "/configuration",
            new { questionIds = new[] { written, score }, required = true });
        var lobby = (await GetJsonAsync(student, $"/api/LiveSessions/{next}/lobby")).GetProperty("data");
        Assert.True(lobby.GetProperty("midcourseSurveyRequired").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await RawAsync(student, HttpMethod.Post, $"/api/LiveSessions/{next}/join", null)).StatusCode);
        var answers = new object[] { new { questionId = written, text = "More practice" }, new { questionId = score, value = 8 } };
        await SendAsync(student, HttpMethod.Post, path, new { answers });
        await SendAsync(student, HttpMethod.Post, path, new { answers });
        await SendAsync(student, HttpMethod.Post, $"/api/LiveSessions/{next}/join", null);

        var aggregate = (await GetJsonAsync(teacher, path + "/results")).GetProperty("data");
        Assert.Equal(1, aggregate.GetProperty("responseCount").GetInt32());
        Assert.True(!aggregate.TryGetProperty("students", out var hidden) || hidden.ValueKind == JsonValueKind.Null);
        Assert.Equal(8d, aggregate.GetProperty("results")[0].GetProperty("average").GetDouble());
        Assert.DoesNotContain("More practice", aggregate.GetRawText());
        var full = (await GetJsonAsync(director, path + "/results")).GetProperty("data");
        Assert.Equal(studentId, full.GetProperty("students").GetProperty("records")[0].GetProperty("studentId").GetInt32());
        Assert.Contains("More practice", full.GetRawText());
    }

    [Fact]
    public async Task Poll_votes_are_hidden_from_students_until_revealed()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        var teacherPolls = new List<JsonElement>();
        var studentPolls = new List<JsonElement>();
        var teacherSawVote = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var studentSawReveal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        teacherHub.On<object?>("PollChanged", p =>
        {
            if (p is null) return;
            var json = JsonSerializer.SerializeToElement(p);
            lock (teacherPolls) teacherPolls.Add(json);
            if (json.GetProperty("totalVotes").GetInt32() == 1) teacherSawVote.TrySetResult();
        });
        studentHub.On<object?>("PollChanged", p =>
        {
            if (p is null) return;
            var json = JsonSerializer.SerializeToElement(p);
            lock (studentPolls) studentPolls.Add(json);
            if (json.GetProperty("revealed").GetBoolean()) studentSawReveal.TrySetResult();
        });

        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("StartPoll", "A layover is…", new[] { "a stop between flights", "a hotel" }, false);
        await studentHub.InvokeAsync("VotePoll", 0);
        await teacherSawVote.Task.WaitAsync(TimeSpan.FromSeconds(8));

        lock (studentPolls)
            Assert.All(studentPolls, p => Assert.Equal(JsonValueKind.Null, p.GetProperty("counts").ValueKind));

        await teacherHub.InvokeAsync("EndPoll", true);
        await studentSawReveal.Task.WaitAsync(TimeSpan.FromSeconds(8));
        lock (studentPolls)
        {
            var last = studentPolls.Last();
            Assert.Equal(1, last.GetProperty("counts")[0].GetInt32());
            Assert.Equal(0, last.GetProperty("myVote").GetInt32());
        }

        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => studentHub.InvokeAsync("StartTimer", 60, "think"));
        await studentHub.InvokeAsync("LeaveRoom");
        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Breakout_v2_three_groups_with_timer_task_and_help()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var ids = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var id = await CreateStudentAsync(director);
            await EnrollAsync(director, classId, id);
            ids.Add(id);
        }
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);

        await using var teacherHub = BuildHub(teacher);
        var studentHubs = new List<HubConnection>();
        foreach (var id in ids)
            studentHubs.Add(BuildHub(await LoginAsync(await StudentEmailAsync(director, id), StudentPw)));

        var latest = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var help = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        teacherHub.On<object>("BreakoutChanged", p =>
        {
            var json = JsonSerializer.SerializeToElement(p);
            if (json.GetProperty("active").GetBoolean())
                latest.TrySetResult(json);
            if (json.GetProperty("helpGroups").GetArrayLength() > 0)
                help.TrySetResult(json);
        });

        await teacherHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        foreach (var h in studentHubs)
        {
            await h.StartAsync();
            await h.InvokeAsync("JoinRoom", sessionId);
        }

        await teacherHub.InvokeAsync("StartBreakoutGroups", 3, 6, "Plan a 3-day trip together.", new[] { "itinerary", "layover" });
        var payload = await latest.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(3, payload.GetProperty("groupCount").GetInt32());
        Assert.Equal(3, payload.GetProperty("groups").GetArrayLength());
        Assert.Equal("Plan a 3-day trip together.", payload.GetProperty("task").GetString());
        Assert.Equal(JsonValueKind.String, payload.GetProperty("endsAtUtc").ValueKind);

        await studentHubs[0].InvokeAsync("CallTeacher");
        var helpPayload = await help.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(1, helpPayload.GetProperty("helpGroups").GetArrayLength());

        await teacherHub.InvokeAsync("EndBreakout");
        foreach (var h in studentHubs)
        {
            await h.InvokeAsync("LeaveRoom");
            await h.DisposeAsync();
        }
        await teacherHub.InvokeAsync("LeaveRoom");
    }

    [Fact]
    public async Task Public_schedule_and_library_catalog_are_anonymous()
    {
        var schedule = await _client.GetAsync("/api/PublicSchedule");
        Assert.Equal(HttpStatusCode.OK, schedule.StatusCode);
        var json = JsonDocument.Parse(await schedule.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean());

        var director = await LoginAsync("director@institute.local", Pw);
        var item = await SendAsync(director, HttpMethod.Post, "/api/Library", new
        {
            title = "Public worksheet",
            description = "Past simple",
            mediaType = 0,
            filePath = "/uploads/library/none.pdf",
            mimeType = "application/pdf"
        });
        var itemId = item.GetProperty("data").GetProperty("id").GetInt32();

        var anonymous = JsonDocument.Parse(await (await _client.GetAsync("/api/Library/catalog")).Content.ReadAsStringAsync()).RootElement;
        Assert.DoesNotContain(anonymous.GetProperty("data").EnumerateArray(), i => i.GetProperty("id").GetInt32() == itemId);

        await SendAsync(director, HttpMethod.Put, $"/api/Library/{itemId}/visibility", new { isPublic = true, level = "A2" });
        anonymous = JsonDocument.Parse(await (await _client.GetAsync("/api/Library/catalog")).Content.ReadAsStringAsync()).RootElement;
        var listed = anonymous.GetProperty("data").EnumerateArray().First(i => i.GetProperty("id").GetInt32() == itemId);
        Assert.True(listed.GetProperty("canOpen").GetBoolean());
        Assert.Equal("A2", listed.GetProperty("level").GetString());
    }

    [Fact]
    public async Task Dashboards_and_search_by_role()
    {
        var staff = await LoginAsync("staff@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var student = await LoginAsync("student@institute.local", Pw);

        var staffDash = await GetJsonAsync(staff, "/api/StaffDashboard");
        Assert.True(staffDash.GetProperty("isSuccess").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await RawAsync(student, HttpMethod.Get, "/api/StaffDashboard", null)).StatusCode);

        var teacherDash = await GetJsonAsync(teacher, "/api/TeacherDashboard");
        Assert.True(teacherDash.GetProperty("data").TryGetProperty("classes", out _));

        var search = await GetJsonAsync(staff, "/api/Search?q=institute");
        Assert.Contains(search.GetProperty("data").GetProperty("hits").EnumerateArray(),
            h => h.GetProperty("kind").GetString() == "user");
        var studentSearch = await GetJsonAsync(student, "/api/Search?q=institute");
        Assert.DoesNotContain(studentSearch.GetProperty("data").GetProperty("hits").EnumerateArray(),
            h => h.GetProperty("kind").GetString() == "user");
    }

    [Fact]
    public async Task Grammar_practice_and_related_course_are_public()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var slug = $"pp-{Guid.NewGuid():N}"[..14];
        var created = await SendAsync(director, HttpMethod.Post, "/api/Grammar", new
        {
            title = "Present perfect continuous",
            slug,
            summary = "For actions that started in the past and continue.",
            level = "B1",
            contentMd = "## When\nI have been learning English for three years.",
            isPublished = true,
            practice = new[]
            {
                new { prompt = "They ___ waiting for 20 minutes.", options = new[] { "are", "have been", "has been" }, correctIndex = 1, explanation = "They → have been" }
            }
        });
        Assert.True(created.GetProperty("isSuccess").GetBoolean(), created.ToString());

        var lesson = JsonDocument.Parse(await (await _client.GetAsync($"/api/Grammar/{slug}")).Content.ReadAsStringAsync()).RootElement;
        var data = lesson.GetProperty("data");
        Assert.Equal(1, data.GetProperty("practice").GetArrayLength());
        Assert.Equal(1, data.GetProperty("practice")[0].GetProperty("correctIndex").GetInt32());
        Assert.True(data.GetProperty("readMinutes").GetInt32() >= 1);

        var bad = await RawAsync(director, HttpMethod.Post, "/api/Grammar", new
        {
            title = "Bad practice",
            slug = slug + "-x",
            summary = "x",
            level = "A1",
            isPublished = false,
            practice = new[] { new { prompt = "Only one option", options = new[] { "a" }, correctIndex = 0, explanation = (string?)null } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Teacher_pins_saved_words_and_grammar_and_students_keep_them()
    {
        var director = await LoginAsync("director@institute.local", Pw);
        var teacher = await LoginAsync("teacher@institute.local", Pw);
        var teacherId = await FindUserIdAsync(director, "Teacher");
        var classId = await CreateClassAsync(director, teacherId);
        var studentId = await CreateStudentAsync(director);
        await EnrollAsync(director, classId, studentId);
        var sessionId = await TestOccurrenceHelper.OpenLiveSessionAsync(_client, teacher, classId);
        var student = await LoginAsync(await StudentEmailAsync(director, studentId), StudentPw);

        var language = await SendAsync(teacher, HttpMethod.Post, "/api/ContentLanguages", new { name = "French" });
        var languageId = language.GetProperty("data").GetProperty("id").GetInt32();

        // A lesson and a word the teacher finds with the pin search instead of typing them again.
        var slug = $"pin-{Guid.NewGuid():N}"[..16];
        var lesson = await SendAsync(director, HttpMethod.Post, "/api/Grammar", new
        {
            title = "Pinned lesson",
            slug,
            languageId,
            summary = "When to use it",
            level = "B1",
            contentMd = "## Form\n\n> have + past participle",
            isPublished = true
        });
        var lessonId = lesson.GetProperty("data").GetProperty("id").GetInt32();
        var wordText = $"pinword{Guid.NewGuid():N}"[..14];
        var word = await SendAsync(teacher, HttpMethod.Post, "/api/Vocabulary",
            new { word = wordText, meaning = "واژهٔ آزمایشی", partOfSpeech = "noun", example = "A test word.", languageId });
        var wordId = word.GetProperty("data").GetProperty("id").GetInt32();

        await using var teacherHub = BuildHub(teacher);
        await using var studentHub = BuildHub(student);
        var wordPinned = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var grammarPinned = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var grammarUnpinned = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        studentHub.On<object>("WordPinned", p => wordPinned.TrySetResult(JsonSerializer.SerializeToElement(p)));
        studentHub.On<object>("GrammarPinned", p => grammarPinned.TrySetResult(JsonSerializer.SerializeToElement(p)));
        studentHub.On<object>("GrammarUnpinned", p => grammarUnpinned.TrySetResult(JsonSerializer.SerializeToElement(p)));
        await teacherHub.StartAsync();
        await studentHub.StartAsync();
        await teacherHub.InvokeAsync("JoinRoom", sessionId);
        await studentHub.InvokeAsync("JoinRoom", sessionId);

        await teacherHub.InvokeAsync("PinBankWord", wordId);
        var w = await wordPinned.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(wordText, w.GetProperty("word").GetProperty("word").GetString());
        Assert.Equal("noun", w.GetProperty("word").GetProperty("partOfSpeech").GetString());
        Assert.Equal(languageId, w.GetProperty("word").GetProperty("languageId").GetInt32());
        await teacherHub.InvokeAsync("PinWordInLanguage", wordText, null, null, "English meaning", null, 1);
        Assert.Contains(studentId, w.GetProperty("autoSavedForUserIds").EnumerateArray().Select(x => x.GetInt32()));

        await teacherHub.InvokeAsync("PinGrammar", lessonId);
        var g = await grammarPinned.Task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(lessonId, g.GetProperty("grammar").GetProperty("grammarLessonId").GetInt32());
        Assert.Equal("Pinned lesson", g.GetProperty("grammar").GetProperty("title").GetString());
        Assert.Equal(languageId, g.GetProperty("grammar").GetProperty("languageId").GetInt32());
        Assert.Contains(studentId, g.GetProperty("autoSavedForUserIds").EnumerateArray().Select(x => x.GetInt32()));

        // The same lesson twice in one session is refused, and students cannot pin.
        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => teacherHub.InvokeAsync("PinGrammar", lessonId));
        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => studentHub.InvokeAsync("PinGrammar", lessonId));
        Assert.Contains("teacher", ex.Message, StringComparison.OrdinalIgnoreCase);

        var pinnedHere = await GetJsonAsync(student, $"/api/LiveSessions/{sessionId}/grammar");
        Assert.True(pinnedHere.GetProperty("data")[0].GetProperty("savedByMe").GetBoolean());

        var words = await GetJsonAsync(student, "/api/WordBank");
        var savedLanguages = words.GetProperty("data").GetProperty("items").EnumerateArray()
            .Where(x => x.GetProperty("word").GetString() == wordText)
            .Select(x => x.GetProperty("languageId").GetInt32())
            .Order()
            .ToArray();
        Assert.Equal(new[] { 1, languageId }, savedLanguages);

        var bank = await GetJsonAsync(student, "/api/GrammarBank");
        var mine = bank.GetProperty("data").EnumerateArray().Single(x => x.GetProperty("grammarLessonId").GetInt32() == lessonId);
        var mineId = mine.GetProperty("id").GetInt32();
        var full = await GetJsonAsync(student, $"/api/GrammarBank/{mineId}");
        Assert.Contains("past participle", full.GetProperty("data").GetProperty("contentMd").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await RawAsync(teacher, HttpMethod.Get, $"/api/GrammarBank/{mineId}", null)).StatusCode);

        // Unpinning removes it from the class; the student keeps it in their list until they remove it.
        var itemId = g.GetProperty("grammar").GetProperty("id").GetInt32();
        await teacherHub.InvokeAsync("UnpinGrammar", itemId);
        Assert.Equal(itemId, (await grammarUnpinned.Task.WaitAsync(TimeSpan.FromSeconds(8))).GetProperty("id").GetInt32());
        Assert.Equal(0, (await GetJsonAsync(student, $"/api/LiveSessions/{sessionId}/grammar")).GetProperty("data").GetArrayLength());
        Assert.Contains((await GetJsonAsync(student, "/api/GrammarBank")).GetProperty("data").EnumerateArray(),
            x => x.GetProperty("id").GetInt32() == mineId);

        await SendAsync(student, HttpMethod.Delete, $"/api/GrammarBank/{mineId}", null);
        Assert.DoesNotContain((await GetJsonAsync(student, "/api/GrammarBank")).GetProperty("data").EnumerateArray(),
            x => x.GetProperty("id").GetInt32() == mineId);

        await studentHub.InvokeAsync("LeaveRoom");
        await teacherHub.InvokeAsync("LeaveRoom");
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private HubConnection BuildHub(string token)
    {
        var hubUrl = new Uri(_client.BaseAddress!, "/hubs/classroom");
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    private async Task EnrollAsync(string token, int classId, int studentUserId)
        => await SendAsync(token, HttpMethod.Post, $"/api/Classes/{classId}/enroll", new { studentUserId });

    private async Task<int> CreateStudentAsync(string token)
    {
        var email = $"rd{Guid.NewGuid():N}"[..12] + "@institute.local";
        var json = await SendAsync(token, HttpMethod.Post, "/api/Users", new
{
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}",
    email,
    firstName = "Redesign",
    lastName = "Student",
    password = StudentPw,
    role = "Student",
    phone = "+12025550123",
    phoneCountryCode = "IR"
});
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<string> StudentEmailAsync(string directorToken, int userId)
        => (await GetJsonAsync(directorToken, $"/api/Users/{userId}")).GetProperty("data").GetProperty("email").GetString()!;

    private async Task<int> CreateClassAsync(string token, int teacherUserId)
    {
        var terms = await GetJsonAsync(token, "/api/Terms");
        var termId = terms.GetProperty("data")[0].GetProperty("id").GetInt32();
        var json = await SendAsync(token, HttpMethod.Post, "/api/Classes", new
        {courseId = await TestCatalog.SeedCourseIdAsync(_client, token), plannedSessionCount = 12, sessionDurationMinutes = 60,
            title = $"RD {Guid.NewGuid():N}"[..14],
            level = "B1",
            termId,
            teacherUserId,
            capacity = 10
        });
        return json.GetProperty("data").GetProperty("id").GetInt32();
    }

    private async Task<int> FindUserIdAsync(string token, string role)
        => (await GetJsonAsync(token, $"/api/Users?role={role}")).GetProperty("data")[0].GetProperty("id").GetInt32();

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.True(json.GetProperty("isSuccess").GetBoolean(), json.ToString());
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    private async Task<JsonElement> GetJsonAsync(string token, string url)
    {
        var res = await RawAsync(token, HttpMethod.Get, url, null);
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{url} → {(int)res.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private async Task<JsonElement> SendAsync(string token, HttpMethod method, string url, object? body)
    {
        var res = await RawAsync(token, method, url, body);
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"{method} {url} → {(int)res.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private async Task<HttpResponseMessage> RawAsync(string token, HttpMethod method, string url, object? body)
    {
        using var req = new HttpRequestMessage(method, url);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }
}
