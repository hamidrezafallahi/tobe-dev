namespace LanguageInstitute.Domain.Enums;

public enum LiveSessionStatus
{
    Open = 0,
    Closed = 1
}

public enum MediaType
{
    Pdf = 0,
    Audio = 1,
    Video = 2,
    Document = 3,
    Worksheet = 4
}

public enum AcademicTermStatus
{
    Open = 0,
    Closed = 1
}

/// <summary>DOMAIN §7.1 EnrollmentStatus</summary>
public enum EnrollmentStatus
{
    PendingPayment = 0,
    Active = 1,
    Suspended = 2,
    Dropped = 3,
    Completed = 4,
    TransferredOut = 5
}

/// <summary>DOMAIN §7.4 OccurrenceStatus</summary>
public enum OccurrenceStatus
{
    Scheduled = 0,
    Live = 1,
    Completed = 2,
    Cancelled = 3
}
