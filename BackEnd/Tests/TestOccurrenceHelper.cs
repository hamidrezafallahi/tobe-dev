using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LanguageInstitute.Tests;

internal static class TestOccurrenceHelper
{
    private static int _slot;

    public static (int DayOfWeek, string StartTime, string EndTime) NextScheduleSlot()
    {
        var n = Interlocked.Increment(ref _slot);
        var hour = 8 + (n % 10);
        var dayOffset = n / 10;
        var day = DateTime.UtcNow.AddDays(dayOffset).DayOfWeek;
        return ((int)day, $"{hour:D2}:00:00", $"{hour + 1:D2}:00:00");
    }

    /// <summary>P079 — create schedule + generate occurrences; returns first occurrence id.</summary>
    public static async Task<int> CreateOccurrenceAsync(HttpClient client, string token, int classId)
    {
        var ids = await CreateOccurrenceBatchAsync(client, token, classId, minCount: 1);
        return ids[0];
    }

    /// <summary>P083 — schedules + generate enough future occurrences (unattached).</summary>
    public static async Task<IReadOnlyList<int>> CreateOccurrenceBatchAsync(
        HttpClient client, string token, int classId, int minCount)
    {
        // weeksAhead max = 12 → need multiple weekday slots for ≥20 occurrences.
        var schedulesNeeded = Math.Max(1, (int)Math.Ceiling(minCount / 12.0));
        for (var s = 0; s < schedulesNeeded; s++)
        {
            var slot = NextScheduleSlot();
            using var sched = AuthedJson(token, HttpMethod.Post, "/api/Schedules", new
            {
                classId,
                dayOfWeek = slot.DayOfWeek,
                startTime = slot.StartTime,
                endTime = slot.EndTime
            });
            (await client.SendAsync(sched)).EnsureSuccessStatusCode();
        }

        using var gen = AuthedJson(token, HttpMethod.Post, "/api/Occurrences/generate", new
        {
            classId,
            weeksAhead = 12
        });
        var genRes = await client.SendAsync(gen);
        genRes.EnsureSuccessStatusCode();
        var occurrences = JsonDocument.Parse(await genRes.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("occurrences")
            .EnumerateArray()
            .Where(o =>
                !o.TryGetProperty("liveSessionId", out var live)
                || live.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            .Select(o => o.GetProperty("id").GetInt32())
            .Distinct()
            .Take(minCount)
            .ToList();

        if (occurrences.Count < minCount)
            throw new InvalidOperationException(
                $"Need {minCount} free occurrences, got {occurrences.Count}.");

        return occurrences;
    }

    /// <summary>P079 — open live session bound to a fresh occurrence for the class.</summary>
    public static async Task<int> OpenLiveSessionAsync(HttpClient client, string token, int classId)
    {
        var occurrenceId = await CreateOccurrenceAsync(client, token, classId);
        return await OpenLiveSessionForOccurrenceAsync(client, token, classId, occurrenceId);
    }

    public static async Task<int> OpenLiveSessionForOccurrenceAsync(
        HttpClient client, string token, int classId, int occurrenceId)
    {
        using var req = AuthedJson(token, HttpMethod.Post, "/api/LiveSessions/open", new
        {
            classId,
            occurrenceId
        });
        var res = await client.SendAsync(req);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("id").GetInt32();
    }

    public static async Task<(int SessionId, int OccurrenceId)> OpenLiveSessionWithOccurrenceAsync(
        HttpClient client, string token, int classId)
    {
        var occurrenceId = await CreateOccurrenceAsync(client, token, classId);
        var sessionId = await OpenLiveSessionForOccurrenceAsync(client, token, classId, occurrenceId);
        return (sessionId, occurrenceId);
    }

    private static HttpRequestMessage AuthedJson(string token, HttpMethod method, string url, object body)
    {
        var req = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }
}
