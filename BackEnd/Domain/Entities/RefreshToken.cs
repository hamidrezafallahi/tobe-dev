namespace LanguageInstitute.Domain.Entities;

public class RefreshToken : BaseEntity
{
    private RefreshToken() { }

    public string Token { get; private set; } = string.Empty;
    public DateTime ExpiryDate { get; private set; }
    public bool IsRevoked { get; private set; }
    public string? ReplacedByToken { get; private set; }
    public string? CreatedByIp { get; private set; }
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;

    public static RefreshToken Create(
        string token,
        DateTime expiryDate,
        int userId,
        string? createdByIp = null,
        int? currentUserId = null)
    {
        var refreshToken = new RefreshToken
        {
            Token = token,
            ExpiryDate = expiryDate,
            UserId = userId,
            CreatedByIp = createdByIp
        };
        refreshToken.MarkCreated(currentUserId ?? userId);
        return refreshToken;
    }

    public void Revoke(string? replacedByToken = null, int? currentUserId = null)
    {
        IsRevoked = true;
        ReplacedByToken = replacedByToken;
        MarkUpdated(currentUserId);
    }

    public bool IsUsable() => !IsRevoked && !IsDeleted && DateTime.UtcNow < ExpiryDate;
}
