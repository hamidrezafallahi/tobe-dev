using System.Collections.Concurrent;
using LanguageInstitute.Application.Dtos;

namespace LanguageInstitute.Application.Common.SessionQuality;

/// <summary>P078 — in-memory ring of recent WebRTC quality samples for Dev dashboard.</summary>
public interface ISessionQualityStore
{
    void Add(SessionQualitySampleDto sample);
    IReadOnlyList<SessionQualitySampleDto> Recent(int take = 100, int? sessionId = null);
    void Clear();
}

public sealed class SessionQualityStore : ISessionQualityStore
{
    private const int MaxSamples = 500;
    private readonly ConcurrentQueue<SessionQualitySampleDto> _samples = new();

    public void Add(SessionQualitySampleDto sample)
    {
        _samples.Enqueue(sample);
        while (_samples.Count > MaxSamples && _samples.TryDequeue(out _))
        {
            // trim
        }
    }

    public IReadOnlyList<SessionQualitySampleDto> Recent(int take = 100, int? sessionId = null)
    {
        take = Math.Clamp(take, 1, MaxSamples);
        var query = _samples.AsEnumerable();
        if (sessionId is int sid)
            query = query.Where(s => s.SessionId == sid);
        return query.Reverse().Take(take).ToList();
    }

    public void Clear()
    {
        while (_samples.TryDequeue(out _))
        {
            // clear
        }
    }
}
