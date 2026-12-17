using System.Security.Cryptography;
using System.Text;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Domain.Entities;

namespace LanguageInstitute.Application.Common.Identity;

/// <summary>Bounded per-process failed-login budget, complementing the existing IP policy.
/// Known accounts share one budget across username, email and phone. Unknown identifiers are keyed without raw PII.</summary>
public sealed class LoginAttemptGate
{
    private readonly object sync = new();
    private readonly Dictionary<string,(DateTime Until,int Count)> attempts = new(StringComparer.Ordinal);
    private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
    private readonly User dummy = User.Create("dummy@guest.invalid","unused","Dummy","Account",1,"+12025550123");
    private string? dummyHash;
    private const int Capacity=10000, Limit=8;
    private static readonly TimeSpan Window=TimeSpan.FromMinutes(5);

    public string Key(int? userId,string identifier)
        => Convert.ToHexString(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(
            userId is int id ? "user:"+id.ToString(System.Globalization.CultureInfo.InvariantCulture) : "identifier:"+identifier)));

    public bool TryAttempt(string id)
    {
        lock(sync)
        {
            var now=DateTime.UtcNow;
            if(attempts.TryGetValue(id,out var current) && current.Until>now)
            {
                if(current.Count>=Limit) return false;
                attempts[id]=(current.Until,current.Count+1);
                return true;
            }
            if(attempts.Count>=Capacity)
            {
                foreach(var expired in attempts.Where(x=>x.Value.Until<=now).Select(x=>x.Key).ToArray()) attempts.Remove(expired);
                if(attempts.Count>=Capacity && !attempts.ContainsKey(id)) return false;
            }
            attempts[id]=(now+Window,1);
            return true;
        }
    }

    public void Succeeded(string id) { lock(sync) attempts.Remove(id); }

    public bool Verify(IPasswordHasherService hasher,User? user,string password)
    {
        string fallback;
        lock(sync) fallback=dummyHash??=hasher.HashPassword(dummy,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        if(user is not null) return hasher.VerifyPassword(user,user.PasswordHash,password);
        _=hasher.VerifyPassword(dummy,fallback,password);
        return false;
    }
}
